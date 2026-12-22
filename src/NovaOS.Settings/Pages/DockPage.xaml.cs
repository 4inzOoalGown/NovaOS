using System.Windows;

namespace NovaOS.Settings.Pages;

public partial class DockPage
{
    public DockPage() => InitializeComponent();

    private void OnTaskbar(object sender, RoutedEventArgs e) => ((SettingsViewModel)DataContext).Shell.Open("ms-settings:taskbar");
}
