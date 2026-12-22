using System.Windows;
using Microsoft.Win32;
using NovaOS.Core.Localization;

namespace NovaOS.Settings.Pages;

public partial class DesktopPage
{
    public DesktopPage() => InitializeComponent();

    private void OnPicture(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Texts.Get("set.wallpaper.own"),
            Filter = $"{Texts.Get("set.wallpaper.files")}|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff",
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            ((SettingsViewModel)DataContext).Desktop.Wallpaper = dialog.FileName;
    }
}
