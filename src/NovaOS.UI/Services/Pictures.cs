using System.Windows;
using Microsoft.Win32;
using NovaOS.Core.Localization;

namespace NovaOS.UI.Services;

public static class Pictures
{
    // null = abgebrochen
    public static string? Choose(Window? owner)
    {
        var dialog = new OpenFileDialog
        {
            Title = Texts.Get("set.wallpaper.own"),
            Filter = $"{Texts.Get("set.wallpaper.files")}|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff",
        };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }
}
