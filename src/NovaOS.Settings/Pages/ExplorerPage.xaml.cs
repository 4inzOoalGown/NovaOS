using System.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public partial class ExplorerPage
{
    public ExplorerPage() => InitializeComponent();

    private void OnOpen(object sender, RoutedEventArgs e) => ((SettingsViewModel)DataContext).Shell.OpenTool(NovaTool.Explorer);
}
