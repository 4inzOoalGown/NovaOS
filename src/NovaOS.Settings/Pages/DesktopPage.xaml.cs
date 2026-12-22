using System.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public partial class DesktopPage
{
    public DesktopPage() => InitializeComponent();

    private void OnPicture(object sender, RoutedEventArgs e)
    {
        if (Pictures.Choose(Window.GetWindow(this)) is { } path)
            ((SettingsViewModel)DataContext).Desktop.Wallpaper = path;
    }
}
