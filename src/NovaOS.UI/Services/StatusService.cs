using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Settings;
using NovaOS.Native.Hardware;

namespace NovaOS.UI.Services;

// Uhrzeit und Messwerte für Dock und Desktop
public sealed class StatusService : ObservableObject, IDisposable
{
    private const long Second = 1000;

    private readonly SettingsStore _settings;
    private readonly DispatcherTimer _timer;
    private readonly SystemStatus _system = new();
    private long _measured = -Second * 60, _slow = -Second * 60, _radioTime = -Second * 60;
    private bool _busy, _paused;
    private string _time = "", _date = "", _shortDate = "";
    private NetworkKind _network;
    private BatteryState? _battery;
    private VolumeState? _volume;
    private double? _cpu;
    private MemoryUsage? _memory;
    private DiskUsage? _disk;
    private IReadOnlyList<RadioInfo> _radios = [];
    private (long Received, long Sent, long Time)? _traffic;
    private string _downText = "–", _upText = "–";

    public sealed record DiskUsage(string Name, long Total, long Free)
    {
        public double Percent => Total == 0 ? 0 : 100.0 * (Total - Free) / Total;
    }

    private sealed record Sample(NetworkKind? Network, BatteryState? Battery, VolumeState? Volume, double? Cpu, MemoryUsage? Memory, DiskUsage? Disk,
        (long Received, long Sent)? Traffic);

    public StatusService(SettingsStore settings, Dispatcher dispatcher)
    {
        _settings = settings;
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Texts.Changed += UpdateAll;
        settings.Changed += OnSettingsChanged;
        Tick();
    }

    public string Time { get => _time; private set => Set(ref _time, value); }
    public string Date { get => _date; private set => Set(ref _date, value); }
    public string ShortDate { get => _shortDate; private set => Set(ref _shortDate, value); }

    public string NetworkIcon => _network switch
    {
        NetworkKind.None => "offline",
        NetworkKind.Ethernet => "ethernet",
        NetworkKind.Wireless => "wifi",
        _ => "globe",
    };
    public string NetworkText => Texts.Get($"network.{_network.ToString().ToLowerInvariant()}");

    public bool HasBattery => _battery is not null;
    public string BatteryIcon => _battery switch
    {
        null => "battery0",
        { IsCharging: true } => "charging",
        { Percent: < 15 } => "battery0",
        { Percent: < 40 } => "battery1",
        { Percent: < 75 } => "battery2",
        _ => "battery3",
    };
    public string BatteryPercent => _battery is null ? "" : Texts.Format("format.percent", _battery.Percent);
    public string BatteryText => _battery is null ? Texts.Get("battery.none")
        : Texts.Format(_battery.IsCharging ? "battery.charging" : _battery.OnMains ? "battery.mains" : "battery.discharging", _battery.Percent);

    public VolumeState? Volume => _volume;
    public string VolumeIcon => _volume is null or { IsMuted: true } or { Level: 0 } ? "mute" : _volume.Level < 0.5 ? "volume-low" : "volume";
    public string VolumeText => _volume is null ? Texts.Get("volume.none")
        : _volume.IsMuted ? Texts.Get("volume.muted")
        : Texts.Format("volume.level", Math.Round(_volume.Level * 100));

    // Funkmodule, leer = keine oder nicht abfragbar
    public IReadOnlyList<RadioInfo> Radios => _radios;
    public bool BluetoothOn => _radios.Any(radio => radio is { Type: RadioType.Bluetooth, IsOn: true });
    public string BluetoothText => Texts.Get(BluetoothOn ? "bluetooth.on" : "bluetooth.off");

    // Datenmenge je Sekunde
    public string DownText { get => _downText; private set => Set(ref _downText, value); }
    public string UpText { get => _upText; private set => Set(ref _upText, value); }

    public double CpuValue => _cpu ?? 0;
    public string CpuText => _cpu is { } value ? Texts.Format("format.percent", Math.Round(value)) : "–";
    public double MemoryValue => _memory?.Percent ?? 0;
    public string MemoryText => _memory is { } value
        ? Texts.Format("format.used", Gigabytes(value.Total - value.Available), Gigabytes(value.Total)) : "–";
    public double DiskValue => _disk?.Percent ?? 0;
    public string DiskText => _disk is { } value ? Texts.Format("format.free", Gigabytes(value.Free)) : "–";
    public string DiskName => _disk?.Name ?? "";

    // Während eines Vollbildprogramms ruht die Abfrage
    public void Pause(bool paused)
    {
        if (_paused == paused)
            return;
        _paused = paused;
        if (paused)
            _timer.Stop();
        else
        {
            _timer.Start();
            Tick();
        }
    }

    public void SetVolume(double level)
    {
        if (AudioVolume.SetLevel(level))
            ReadVolume();
    }

    public async Task RefreshRadiosAsync()
    {
        var radios = await Native.Hardware.Radios.ReadAsync();
        if (_radios.SequenceEqual(radios))
            return;
        _radios = radios;
        RaiseAll(nameof(Radios), nameof(BluetoothOn), nameof(BluetoothText));
    }

    public void ToggleMute()
    {
        if (_volume is not null && AudioVolume.SetMuted(!_volume.IsMuted))
            ReadVolume();
    }

    public void Dispose()
    {
        _timer.Stop();
        Texts.Changed -= UpdateAll;
        _settings.Changed -= OnSettingsChanged;
    }

    // Abstand bis zur nächsten Abfrage, genau zum Wechsel von Sekunde oder Minute
    public static TimeSpan NextTick(DateTime now, bool seconds)
    {
        const int late = 15;
        var toSecond = 1000 - now.Millisecond;
        var toChange = seconds ? toSecond : (59 - now.Second) * 1000 + toSecond;
        return TimeSpan.FromMilliseconds(Math.Min(toChange, 2000) + late);
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null or DockSettings && property is null or nameof(DockSettings.ShowSeconds) && !_paused)
            Tick();
    }

    private void Tick()
    {
        UpdateClock();
        _timer.Interval = NextTick(DateTime.Now, _settings.Current.Dock.ShowSeconds);
        var now = Environment.TickCount64;
        if (now - _radioTime >= 30 * Second)
        {
            _radioTime = now;
            _ = RefreshRadiosAsync();
        }
        if (now - _measured < 1900)
            return;
        _measured = now;
        var slow = now - _slow >= 10 * Second - 100;
        if (slow)
            _slow = now;
        Measure(slow);
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        Time = now.ToString(_settings.Current.Dock.ShowSeconds ? "T" : "t", Texts.Culture);
        Date = now.ToString(Texts.Get("format.date"), Texts.Culture);
        ShortDate = now.ToString("d", Texts.Culture);
    }

    private async void Measure(bool slow)
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            var traffic = _settings.Current.Desktop is { Enabled: true, ShowNetwork: true };
            Apply(await Task.Run(() => new Sample(slow ? SystemStatus.Network() : null, SystemStatus.Battery(), AudioVolume.Read(),
                _system.CpuPercent(), SystemStatus.Memory(), slow ? ReadDisk() : _disk, traffic ? SystemStatus.Traffic() : null)));
        }
        catch (Exception error)
        {
            Log.Error("Systemstatus nicht gelesen", error);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Apply(Sample sample)
    {
        if (sample.Network is { } network && Set(ref _network, network, nameof(NetworkIcon)))
            Raise(nameof(NetworkText));
        if (Set(ref _battery, sample.Battery, nameof(HasBattery)))
            RaiseAll(nameof(BatteryIcon), nameof(BatteryPercent), nameof(BatteryText));
        ApplyVolume(sample.Volume);
        if (Set(ref _cpu, sample.Cpu is { } cpu ? Math.Round(cpu) : null, nameof(CpuValue)))
            Raise(nameof(CpuText));
        if (Set(ref _memory, sample.Memory?.Rounded(), nameof(MemoryValue)))
            Raise(nameof(MemoryText));
        if (Set(ref _disk, sample.Disk, nameof(DiskValue)))
            RaiseAll(nameof(DiskText), nameof(DiskName));
        ApplyTraffic(sample.Traffic);
    }

    private void ApplyTraffic((long Received, long Sent)? now)
    {
        var time = Environment.TickCount64;
        if (now is { } current && _traffic is { } last && time > last.Time && current.Received >= last.Received && current.Sent >= last.Sent)
        {
            var seconds = (time - last.Time) / 1000.0;
            DownText = ByteRate.Format((current.Received - last.Received) / seconds, Texts.Culture);
            UpText = ByteRate.Format((current.Sent - last.Sent) / seconds, Texts.Culture);
        }
        else
        {
            DownText = UpText = "–";
        }
        _traffic = now is { } value ? (value.Received, value.Sent, time) : null;
    }

    private void ReadVolume() => ApplyVolume(AudioVolume.Read());

    private void ApplyVolume(VolumeState? volume)
    {
        if (Set(ref _volume, volume, nameof(Volume)))
            RaiseAll(nameof(VolumeIcon), nameof(VolumeText));
    }

    private void UpdateAll()
    {
        UpdateClock();
        Raise("");
    }

    private void RaiseAll(params ReadOnlySpan<string> names)
    {
        foreach (var name in names)
            Raise(name);
    }

    private static DiskUsage? ReadDisk() =>
        SystemStatus.SystemDrive() is { } drive ? new DiskUsage(drive.Name.TrimEnd('\\'), drive.TotalSize, drive.AvailableFreeSpace) : null;

    private static double Gigabytes(double bytes) => bytes / (1024 * 1024 * 1024);
}
