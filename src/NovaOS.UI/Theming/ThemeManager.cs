using System.Windows;
using System.Windows.Media;
using NovaOS.Core.Appearance;
using NovaOS.Core.Settings;
using NovaOS.Native.Hardware;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Theming;

// Farben der Oberfläche
public static class ThemeManager
{
    public static Palette Current { get; private set; } = Palette.Create(true, NovaColor.Parse(AppearanceSettings.DefaultAccent));

    public static event Action? Changed;

    public static void Apply(AppearanceSettings settings)
    {
        var dark = settings.Theme switch
        {
            NovaTheme.Dark => true,
            NovaTheme.Light => false,
            _ => !SystemFacts.PrefersLight(),
        };
        var palette = Palette.Create(dark, NovaColor.Parse(settings.Accent));
        var highContrast = SystemParameters.HighContrast;
        Current = palette;
        Motion.IsEnabled = settings.Animations && SystemParameters.ClientAreaAnimation;

        Set("Background", palette.Background);
        Set("Surface", palette.Surface);
        Set("SurfaceAlt", palette.SurfaceAlt);
        // Ohne Weichzeichner kaum durchscheinend
        var transparency = Backdrop.IsSupported ? settings.Transparency : Math.Min(settings.Transparency, 10);
        Set("Glass", highContrast || !Backdrop.IsAllowed ? palette.Surface : palette.Glass(transparency));
        Set("Scrim", highContrast || !Backdrop.IsAllowed ? palette.Background : palette.Background.WithAlpha(0.55));
        Set("Card", highContrast ? palette.SurfaceAlt : NovaColor.White.WithAlpha(dark ? 0.05 : 0.8));
        Set("Field", highContrast ? palette.SurfaceAlt : palette.Overlay.WithAlpha(dark ? 0.05 : 0.04));
        Set("Track", palette.Overlay.WithAlpha(0.14));
        Set("Border", highContrast ? palette.Text : palette.Border);
        Set("Hover", palette.Hover);
        Set("Pressed", palette.Pressed);
        Set("Text", palette.Text);
        Set("TextMuted", highContrast ? palette.Text : palette.TextMuted);
        Set("Accent", palette.Accent);
        Set("AccentHover", palette.AccentHover);
        Set("AccentSoft", palette.AccentSoft);
        Set("AccentText", palette.AccentText);
        Set("OnAccent", palette.OnAccent);
        Set("Secondary", palette.Secondary);
        Set("Success", palette.Success);
        Set("Warning", palette.Warning);
        Set("Error", palette.Error);
        Changed?.Invoke();
    }

    public static Color ToColor(NovaColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

    public static SolidColorBrush ToBrush(NovaColor color)
    {
        var brush = new SolidColorBrush(ToColor(color));
        brush.Freeze();
        return brush;
    }

    private static void Set(string name, NovaColor color) => Application.Current.Resources[$"Nova.{name}"] = ToBrush(color);
}
