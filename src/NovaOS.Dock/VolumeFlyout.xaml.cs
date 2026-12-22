using System.ComponentModel;
using System.Windows;
using NovaOS.Core.Localization;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

public partial class VolumeFlyout
{
    private readonly INovaShell _shell;
    private bool _updating;

    public VolumeFlyout(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        DataContext = shell.Status;
        Refresh();
        shell.Status.PropertyChanged += OnStatusChanged;
        Closed += (_, _) => shell.Status.PropertyChanged -= OnStatusChanged;
    }

    private void OnStatusChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StatusService.Volume))
            Refresh();
    }

    private void Refresh()
    {
        var volume = _shell.Status.Volume;
        Controls.Visibility = volume is null ? Visibility.Collapsed : Visibility.Visible;
        Missing.Visibility = volume is null ? Visibility.Visible : Visibility.Collapsed;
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

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        _shell.Open("ms-settings:sound");
        CloseOnce();
    }
}
