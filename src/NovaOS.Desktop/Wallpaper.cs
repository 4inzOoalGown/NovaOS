using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;
using NovaOS.UI.Theming;

namespace NovaOS.Desktop;

public static class Wallpaper
{
    // null = einfarbiger Hintergrund
    public static ImageSource? Load(string wallpaper, int pixelWidth)
    {
        var name = wallpaper switch
        {
            DesktopSettings.WallpaperPlain => null,
            DesktopSettings.WallpaperNight => "nova-night",
            DesktopSettings.WallpaperDay => "nova-day",
            DesktopSettings.WallpaperAuto => ThemeManager.Current.IsDark ? "nova-night" : "nova-day",
            _ => "",
        };
        if (name is null)
            return null;
        var uri = name.Length > 0 ? new Uri($"pack://application:,,,/NovaOS.UI;component/Resources/{name}.jpg") : null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = pixelWidth;
            image.UriSource = uri ?? new Uri(wallpaper, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is IOException or UriFormatException or NotSupportedException or UnauthorizedAccessException or FileFormatException)
        {
            Log.Error($"Hintergrundbild nicht geladen: {wallpaper}", error);
            return null;
        }
    }
}
