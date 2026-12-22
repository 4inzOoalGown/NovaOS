using System.Windows;

namespace NovaOS.Settings.Pages;

public partial class WindowsPage
{
    public WindowsPage() => InitializeComponent();

    private void OnMultitasking(object sender, RoutedEventArgs e) => ((SettingsViewModel)DataContext).Shell.Open("ms-settings:multitasking");
}
