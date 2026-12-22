using NovaOS.Core.Settings;

namespace NovaOS.Core.Layout;

// Lage des Docks auf einem Bildschirm
public static class DockLayout
{
    public const int Margin = 8;
    public const int RevealStrip = 2;

    // Streifen am Bildschirmrand: Dock samt Abstand
    public static PixelRect Strip(PixelRect area, DockEdge edge, int size, double scale)
    {
        var thickness = Scale(size + Margin, scale);
        return edge switch
        {
            DockEdge.Top => area with { Bottom = area.Top + thickness },
            DockEdge.Left => area with { Right = area.Left + thickness },
            DockEdge.Right => area with { Left = area.Right - thickness },
            _ => area with { Top = area.Bottom - thickness },
        };
    }

    // Sichtbares Fenster innerhalb des Streifens
    public static PixelRect Window(PixelRect strip, DockEdge edge, double scale)
    {
        var margin = Scale(Margin, scale);
        var window = new PixelRect(strip.Left + margin, strip.Top + margin, strip.Right - margin, strip.Bottom - margin);
        return edge switch
        {
            DockEdge.Top => window with { Bottom = strip.Bottom },
            DockEdge.Left => window with { Right = strip.Right },
            DockEdge.Right => window with { Left = strip.Left },
            _ => window with { Top = strip.Top },
        };
    }

    // Ausgeblendet bleibt nur ein schmaler Rand für die Maus
    public static PixelRect Hidden(PixelRect window, PixelRect area, DockEdge edge, double scale)
    {
        var strip = Math.Max(1, Scale(RevealStrip, scale));
        var (x, y) = edge switch
        {
            DockEdge.Top => (0, area.Top + strip - window.Bottom),
            DockEdge.Left => (area.Left + strip - window.Right, 0),
            DockEdge.Right => (area.Right - strip - window.Left, 0),
            _ => (0, area.Bottom - strip - window.Top),
        };
        return new PixelRect(window.Left + x, window.Top + y, window.Right + x, window.Bottom + y);
    }

    // Fläche, die neben dem Dock frei bleibt
    public static PixelRect Remaining(PixelRect area, PixelRect dock, DockEdge edge) => edge switch
    {
        DockEdge.Top => area with { Top = Math.Max(area.Top, dock.Bottom) },
        DockEdge.Left => area with { Left = Math.Max(area.Left, dock.Right) },
        DockEdge.Right => area with { Right = Math.Min(area.Right, dock.Left) },
        _ => area with { Bottom = Math.Min(area.Bottom, dock.Top) },
    };

    // Fenster neben dem Dock
    public static PixelRect Flyout(PixelRect dock, PixelRect area, DockEdge edge, int anchor, int width, int height, double scale)
    {
        var gap = Scale(Margin, scale);
        var (left, top) = edge switch
        {
            DockEdge.Top => (anchor - width / 2, dock.Bottom + gap),
            DockEdge.Left => (dock.Right + gap, anchor - height / 2),
            DockEdge.Right => (dock.Left - gap - width, anchor - height / 2),
            _ => (anchor - width / 2, dock.Top - gap - height),
        };
        left = Math.Clamp(left, area.Left + gap, Math.Max(area.Left + gap, area.Right - gap - width));
        top = Math.Clamp(top, area.Top + gap, Math.Max(area.Top + gap, area.Bottom - gap - height));
        return new PixelRect(left, top, left + width, top + height);
    }

    public static int Scale(double value, double scale) => (int)Math.Round(value * scale);
}
