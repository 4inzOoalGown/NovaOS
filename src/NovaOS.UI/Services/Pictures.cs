using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using NovaOS.Core.Localization;

namespace NovaOS.UI.Services;

public static class Pictures
{
    // null = kein lesbares Bild
    public static ImageSource? Load(string path, int height)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelHeight = height;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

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
