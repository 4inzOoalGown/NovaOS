namespace NovaOS.Core.Appearance;

// Farben von NovaUI, abgeleitet aus Modus und Akzentfarbe
public sealed record Palette
{
    public required bool IsDark { get; init; }
    public required NovaColor Background { get; init; }
    public required NovaColor Surface { get; init; }
    public required NovaColor SurfaceAlt { get; init; }
    public required NovaColor Text { get; init; }
    public required NovaColor TextMuted { get; init; }
    public required NovaColor Accent { get; init; }
    public required NovaColor OnAccent { get; init; }
    public required NovaColor AccentText { get; init; }

    // Farben stammen aus einem Kontrastdesign von Windows
    public bool IsContrast { get; init; }

    public NovaColor Overlay => IsDark && !IsContrast ? NovaColor.White : Text;
    public NovaColor Border => IsContrast ? Text : Overlay.WithAlpha(IsDark ? 0.09 : 0.12);
    public NovaColor Hover => Overlay.WithAlpha(IsContrast ? 0.16 : IsDark ? 0.08 : 0.06);
    public NovaColor Pressed => Overlay.WithAlpha(IsContrast ? 0.26 : IsDark ? 0.04 : 0.11);
    public NovaColor AccentHover => IsContrast ? Accent : Accent.Mix(IsDark ? NovaColor.White : Text, 0.12);
    public NovaColor AccentSoft => IsContrast ? Text.WithAlpha(0.22) : Accent.WithAlpha(0.18);
    public NovaColor Secondary { get; init; } = NovaColor.Parse("#22D3EE");
    public NovaColor Success { get; init; } = NovaColor.Parse("#22C55E");
    public NovaColor Warning { get; init; } = NovaColor.Parse("#F59E0B");
    public NovaColor Error { get; init; } = NovaColor.Parse("#EF4444");

    // Transparenz 0 bis 100
    public NovaColor Glass(int transparency) => Surface.WithAlpha(1 - Math.Clamp(transparency, 0, 100) / 100.0 * 0.5);

    public static Palette Create(bool dark, NovaColor accent)
    {
        var background = NovaColor.Parse(dark ? "#090C14" : "#F3F5FA");
        var surface = NovaColor.Parse(dark ? "#111827" : "#FFFFFF");
        return new Palette
        {
            IsDark = dark,
            Background = background,
            Surface = surface,
            SurfaceAlt = NovaColor.Parse(dark ? "#1A2235" : "#E8ECF5"),
            Text = NovaColor.Parse(dark ? "#F8FAFC" : "#0F172A"),
            TextMuted = NovaColor.Parse(dark ? "#94A3B8" : "#526077"),
            Accent = accent,
            OnAccent = ReadableOn(accent),
            AccentText = Readable(accent, surface, dark),
        };
    }

    public static Palette Contrast(NovaColor window, NovaColor text, NovaColor highlight, NovaColor onHighlight, NovaColor link) => new()
    {
        IsContrast = true,
        IsDark = NovaColor.White.ContrastTo(window) > window.ContrastTo(new NovaColor(0, 0, 0)),
        Background = window,
        Surface = window,
        SurfaceAlt = window,
        Text = text,
        TextMuted = text,
        Accent = highlight,
        OnAccent = onHighlight,
        AccentText = link,
        Secondary = link,
        Success = text,
        Warning = text,
        Error = text,
    };

    private static NovaColor ReadableOn(NovaColor accent)
    {
        var dark = NovaColor.Parse("#0B1020");
        return NovaColor.White.ContrastTo(accent) >= 3.5 ? NovaColor.White : dark;
    }

    // Lesbare Variante der Akzentfarbe
    private static NovaColor Readable(NovaColor accent, NovaColor surface, bool dark)
    {
        var target = dark ? NovaColor.White : new NovaColor(0, 0, 0);
        for (var step = 0; step <= 20; step++)
        {
            var color = accent.Mix(target, step / 20.0);
            if (color.ContrastTo(surface) >= 4.5)
                return color;
        }
        return target;
    }
}
