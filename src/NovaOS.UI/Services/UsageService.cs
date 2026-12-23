using System.IO;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Settings;
using NovaOS.Native.Monitoring;

namespace NovaOS.UI.Services;

// Zählt mit, welches Programm vorn ist, nur wenn eingeschaltet
public sealed class UsageService : IDisposable
{
    private const int SaveEvery = 60;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5), Away = TimeSpan.FromMinutes(5);

    private readonly SettingsStore _settings;
    private readonly DispatcherTimer _timer;
    private int _ticks;
    private bool _locked, _changed;

    public UsageService(SettingsStore settings, NovaPaths paths, Dispatcher dispatcher)
    {
        _settings = settings;
        Log = new UsageLog(paths.Usage);
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = Interval };
        _timer.Tick += (_, _) => Count(ForegroundReader.Program(Away));
        settings.Changed += OnSettingsChanged;
        Update();
    }

    public UsageLog Log { get; }
    public bool IsCounting => _timer.IsEnabled;

    public void Pause(bool locked)
    {
        _locked = locked;
        Update();
    }

    public void Count(string? program)
    {
        if (program is null)
            return;
        Log.Add(program, Interval, Today);
        _changed = true;
        if (++_ticks % SaveEvery == 0)
            Save();
    }

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public void Clear()
    {
        _changed = false;
        Try(Log.Clear);
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _timer.Stop();
        Save();
    }

    private void Save()
    {
        if (!_changed)
            return;
        _changed = false;
        Try(() => Log.Save(Today));
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Core.Diagnostics.Log.Error("Nutzung nicht gespeichert", error);
        }
    }

    private void Update() => _timer.IsEnabled = !_locked && _settings.Current.Monitor.CountUsage && NovaModules.IsOn(_settings.Current, NovaModule.Monitor);

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is not (null or MonitorSettings or ModuleSettings))
            return;
        Update();
        if (!IsCounting)
            Save();
    }
}
