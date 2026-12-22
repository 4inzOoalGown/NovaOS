using System.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Desktop;

public partial class WelcomeWindow
{
    private readonly INovaShell _shell;

    public WelcomeWindow(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
    }

    private void OnPersonalize(object sender, RoutedEventArgs e)
    {
        _shell.OpenSettings("appearance");
        Close();
    }

    private void OnGo(object sender, RoutedEventArgs e) => Close();
}
