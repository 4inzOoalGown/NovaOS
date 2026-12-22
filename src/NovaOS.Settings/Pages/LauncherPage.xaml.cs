using System.Windows;
using System.Windows.Controls;

namespace NovaOS.Settings.Pages;

public partial class LauncherPage
{
    public LauncherPage() => InitializeComponent();

    private void OnClear(object sender, RoutedEventArgs e)
    {
        var model = (SettingsViewModel)DataContext;
        model.Shell.Apps.ClearHistory();
        ((Button)sender).IsEnabled = false;
    }
}
