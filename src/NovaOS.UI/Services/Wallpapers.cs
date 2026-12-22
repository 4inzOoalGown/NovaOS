using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovaOS.Core.Appearance;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.UI.Theming;

namespace NovaOS.UI.Services;

// Mitgelieferte und eigene Hintergrundbilder
public static class Wallpapers
{
    private static readonly Dictionary<(string, bool), Brush> Previews = [];

    // null = einfarbiger Hintergrund. dark entscheidet nur beim automatischen Bild.
    public static ImageSource? Load(string wallpaper, int pixelWidth, bool? dark = null)
    {
        var name = wallpaper switch
        {
            DesktopSettings.WallpaperPlain => null,
            DesktopSettings.WallpaperAuto => dark ?? ThemeManager.Current.IsDark ? DesktopSettings.WallpaperNight : DesktopSettings.WallpaperDay,
            _ when DesktopSettings.IsBuiltIn(wallpaper) => wallpaper.ToLowerInvariant(),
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
        catch (Exception error) when (error is IOException or UriFormatException or NotSupportedException or UnauthorizedAccessException or FileFormatException or ArgumentException)
        {
            Log.Error($"Hintergrundbild nicht geladen: {wallpaper}", error);
            return null;
        }
    }

    public static string NameOf(string wallpaper) => Texts.Get(wallpaper switch
    {
        DesktopSettings.WallpaperAuto => "option.auto",
        DesktopSettings.WallpaperNight => "option.night",
        DesktopSettings.WallpaperDay => "option.day",
        DesktopSettings.WallpaperPlain => "option.plain",
        "aurora" => "option.aurora",
        "dusk" => "option.dusk",
        "graphite" => "option.graphite",
        _ => "option.ownpicture",
    });

    // Kleine Vorschau für die Einstellungen
    public static Brush Preview(string wallpaper, bool dark)
    {
        if (Previews.TryGetValue((wallpaper, dark), out var known))
            return known;
        Brush brush = Load(wallpaper, 360, dark) is { } image
            ? new ImageBrush(image) { Stretch = Stretch.UniformToFill }
            : ThemeManager.ToBrush(Palette.Create(dark, NovaColor.Parse(AppearanceSettings.DefaultAccent)).Background);
        if (brush.CanFreeze)
            brush.Freeze();
        return Previews[(wallpaper, dark)] = brush;
    }
}
