using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Settings;
using NovaOS.Native.Hardware;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Dock;

public sealed class QuickTile(string id) : ObservableObject
{
    private string _icon = "", _title = "", _detail = "";
    private bool _isOn, _isEnabled = true;

    public string Id { get; } = id;
    public string Icon { get => _icon; set => Set(ref _icon, value); }
    public string Title { get => _title; set => Set(ref _title, value); }
    public string Detail { get => _detail; set => Set(ref _detail, value); }
    public bool IsOn { get => _isOn; set => Set(ref _isOn, value); }
    public bool IsEnabled { get => _isEnabled; set => Set(ref _isEnabled, value); }
}

// Schalter für Funk und Darstellung, virtuelle Desktops, Lautstärke
public partial class QuickFlyout
{
    private readonly INovaShell _shell;
    private readonly DispatcherTimer _timer;
    private readonly QuickTile _wireless = new("wireless"), _bluetooth = new("bluetooth"), _dark = new("dark");
    private readonly QuickTile _screenshot = new("screenshot"), _overview = new("overview"), _desktop = new("desktop");
    private ConnectionInfo? _connection;
    private IReadOnlyList<string> _devices = [];
    private string? _refused;
    private bool _updating, _busy;

    public QuickFlyout(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        DataContext = shell.Status;
        Tiles.ItemsSource = new[] { _wireless, _bluetooth, _dark, _screenshot, _overview, _desktop };
        (_screenshot.Icon, _overview.Icon, _desktop.Icon) = ("image", "overview", "display");
        ShowTiles();
        ShowVolume();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        shell.Status.PropertyChanged += OnStatusChanged;
        ThemeManager.Changed += ShowTiles;
        Closed += (_, _) =>
        {
            _timer.Stop();
            shell.Status.PropertyChanged -= OnStatusChanged;
            ThemeManager.Changed -= ShowTiles;
        };
        Refresh();
        ReadDevice();
    }

    // Namen und Zustände frisch von Windows
    private async void Refresh()
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            await _shell.Status.RefreshRadiosAsync();
            _connection = await Task.Run(Radios.Connection);
            _devices = _shell.Status.BluetoothOn ? await Radios.ConnectedBluetoothAsync() : [];
            ShowTiles();
        }
        finally
        {
            _busy = false;
        }
    }

    private async void ReadDevice()
    {
        Device.Text = await Task.Run(AudioVolume.DeviceName) ?? "";
        Device.Visibility = Device.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowTiles()
    {
        var status = _shell.Status;
        if (status.Radios.FirstOrDefault(radio => radio.Type == RadioType.Wireless) is { } wireless)
        {
            (_wireless.Title, _wireless.Icon, _wireless.IsOn, _wireless.IsEnabled) = (Texts.Get("quick.wifi"), "wifi", wireless.IsOn, !wireless.IsLocked);
            _wireless.Detail = Detail(RadioType.Wireless) ?? (wireless.IsLocked ? Texts.Get("quick.locked")
                : !wireless.IsOn ? Texts.Get("quick.off")
                : _connection is { IsWireless: true, Name.Length: > 0 } ? _connection.Name : Texts.Get("quick.notconnected"));
        }
        else
        {
            (_wireless.Title, _wireless.Icon, _wireless.IsOn, _wireless.IsEnabled) = (Texts.Get("quick.network"), status.NetworkIcon, false, true);
            _wireless.Detail = _connection is { Name.Length: > 0 } ? _connection.Name : status.NetworkText;
        }

        _bluetooth.Title = Texts.Get("quick.bluetooth");
        _bluetooth.Icon = "bluetooth";
        if (status.Radios.FirstOrDefault(radio => radio.Type == RadioType.Bluetooth) is { } bluetooth)
        {
            (_bluetooth.IsOn, _bluetooth.IsEnabled) = (bluetooth.IsOn, !bluetooth.IsLocked);
            _bluetooth.Detail = Detail(RadioType.Bluetooth) ?? (bluetooth.IsLocked ? Texts.Get("quick.locked")
                : !bluetooth.IsOn ? Texts.Get("quick.off")
                : _devices.Count > 0 ? string.Join(", ", _devices) : Texts.Get("quick.nodevice"));
        }
        else
        {
            (_bluetooth.IsOn, _bluetooth.IsEnabled, _bluetooth.Detail) = (false, false, Texts.Get("quick.unavailable"));
        }

        var dark = ThemeManager.Current.IsDark;
        (_dark.Title, _dark.Icon, _dark.IsOn, _dark.Detail) = (Texts.Get("quick.dark"), dark ? "moon" : "sun", dark, Texts.Get(dark ? "quick.on" : "quick.off"));
        (_screenshot.Title, _screenshot.Detail) = (Texts.Get("quick.screenshot"), Texts.Get("quick.screenshot.info"));
        (_overview.Title, _overview.Detail) = (Texts.Get("quick.overview"), Texts.Get("quick.overview.info"));
        (_desktop.Title, _desktop.Detail) = (Texts.Get("quick.desktop"), Texts.Get("quick.desktop.info"));
    }

    private string? Detail(RadioType type) => _refused == type.ToString() ? Texts.Get("quick.refused") : null;

    private async void Toggle(QuickTile tile, RadioType type)
    {
        tile.IsEnabled = false;
        _refused = await Radios.SetAsync(type, !tile.IsOn) ? null : type.ToString();
        await _shell.Status.RefreshRadiosAsync();
        ShowTiles();
        Refresh();
    }

    private void OnTile(object sender, RoutedEventArgs e)
    {
        var tile = (QuickTile)((FrameworkElement)sender).DataContext;
        switch (tile.Id)
        {
            case "wireless" when _shell.Status.Radios.Any(radio => radio.Type == RadioType.Wireless):
                Toggle(tile, RadioType.Wireless);
                break;
            case "wireless":
                Leave(() => _shell.Open("ms-settings:network"));
                break;
            case "bluetooth":
                Toggle(tile, RadioType.Bluetooth);
                break;
            case "dark":
                _shell.Settings.Current.Appearance.Theme = ThemeManager.Current.IsDark ? NovaTheme.Light : NovaTheme.Dark;
                break;
            case "screenshot":
                Leave(() => _shell.Open("ms-screenclip:"));
                break;
            case "overview":
                Leave(_shell.ToggleOverview);
                break;
            default:
                Leave(_shell.Windows.ToggleDesktop);
                break;
        }
    }

    // Rechtsklick führt zur passenden Seite der Windows-Einstellungen
    private void OnTileSettings(object sender, MouseButtonEventArgs e)
    {
        var target = ((QuickTile)((FrameworkElement)sender).DataContext).Id switch
        {
            "wireless" => "ms-settings:network-wifi",
            "bluetooth" => "ms-settings:bluetooth",
            _ => null,
        };
        if (target is not null)
            Leave(() => _shell.Open(target));
    }

    private void OnDesktop(object sender, RoutedEventArgs e)
    {
        var action = Enum.Parse<DesktopAction>((string)((FrameworkElement)sender).Tag);
        Leave(() => VirtualDesktops.Send(action));
    }

    private void OnLink(object sender, RoutedEventArgs e)
    {
        var target = (string)((FrameworkElement)sender).Tag;
        Leave(() => _shell.Open(target));
    }

    private void OnSettings(object sender, RoutedEventArgs e) => Leave(() => _shell.OpenSettings());

    // Erst schließen, dann handeln, damit der Fokus frei ist
    private void Leave(Action action)
    {
        CloseOnce();
        Dispatcher.BeginInvoke(DispatcherPriority.Background, action);
    }

    private void OnStatusChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StatusService.Volume) or "")
            ShowVolume();
        if (e.PropertyName is nameof(StatusService.Radios) or nameof(StatusService.NetworkText) or "")
            ShowTiles();
    }

    private void ShowVolume()
    {
        var volume = _shell.Status.Volume;
        Controls.IsEnabled = volume is not null;
        if (volume is null)
            Percent.Text = "–";
        if (volume is null || Level.IsMouseCaptureWithin)
            return;
        _updating = true;
        Level.Value = Math.Round(volume.Level * 100);
        _updating = false;
        ShowPercent();
    }

    private void OnLevel(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating || Percent is null)
            return;
        _shell.Status.SetVolume(Level.Value / 100);
        ShowPercent();
    }

    private void ShowPercent() => Percent.Text = Texts.Format("format.percent", Math.Round(Level.Value));

    private void OnMute(object sender, RoutedEventArgs e) => _shell.Status.ToggleMute();
}
