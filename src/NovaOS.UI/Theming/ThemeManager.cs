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

    // Textgröße, 1 = normal
    public static double TextScale { get; private set; } = 1;

    public static event Action? Changed;

    // Verkleinert, wenn ein Fenster sonst nicht auf den Bildschirm passt
    public static double TextScaleFor(double width, double height)
    {
        var area = SystemParameters.WorkArea;
        return Math.Max(1, Math.Min(TextScale, Math.Min(area.Width / width, area.Height / height)));
    }

    public static Transform Zoom(double scale)
    {
        if (scale == 1)
            return Transform.Identity;
        var transform = new ScaleTransform(scale, scale);
        transform.Freeze();
        return transform;
    }

    public static void Apply(AppearanceSettings settings) => Apply(settings, SystemParameters.HighContrast ? ReadContrast() : null);

    // contrast = Kontrastdesign statt der eigenen Farben
    public static void Apply(AppearanceSettings settings, Palette? contrast)
    {
        var dark = settings.Theme switch
        {
            NovaTheme.Dark => true,
            NovaTheme.Light => false,
            _ => !SystemFacts.PrefersLight(),
        };
        var palette = contrast ?? Palette.Create(dark, NovaColor.Parse(settings.Accent));
        var highContrast = palette.IsContrast;
        dark = palette.IsDark;
        TextScale = settings.TextSize == 0 ? Math.Clamp(SystemFacts.TextScale(), 1, AppearanceSettings.MaxTextSize / 100.0) : settings.TextSize / 100.0;
        Application.Current.Resources["Nova.Zoom"] = Zoom(TextScale);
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
        Set("Track", palette.Overlay.WithAlpha(highContrast ? 0.3 : 0.14));
        Set("Border", palette.Border);
        Set("Hover", palette.Hover);
        Set("Pressed", palette.Pressed);
        Set("Text", palette.Text);
        Set("TextMuted", palette.TextMuted);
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

    private static Palette ReadContrast() => Palette.Contrast(From(SystemColors.WindowColor), From(SystemColors.WindowTextColor),
        From(SystemColors.HighlightColor), From(SystemColors.HighlightTextColor), From(SystemColors.HotTrackColor));

    private static NovaColor From(Color color) => new(color.R, color.G, color.B);

    public static Color ToColor(NovaColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

    public static SolidColorBrush ToBrush(NovaColor color)
    {
        var brush = new SolidColorBrush(ToColor(color));
        brush.Freeze();
        return brush;
    }

    private static void Set(string name, NovaColor color) => Application.Current.Resources[$"Nova.{name}"] = ToBrush(color);
}
