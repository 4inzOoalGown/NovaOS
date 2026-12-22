using NovaOS.Core.Layout;

namespace NovaOS.Core.Windowing;

public enum SnapZone
{
    Left, Right, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight,
    LeftThird, MiddleThird, RightThird, LeftTwoThirds, RightTwoThirds, Center, Maximize,
}

// Zielflächen beim Anordnen von Fenstern
public static class SnapLayout
{
    private const int MaxBorder = 40;

    public static PixelRect Place(PixelRect area, SnapZone zone, int gap)
    {
        if (zone == SnapZone.Maximize)
            return area;
        var (left, top, right, bottom) = Share(zone);
        return new PixelRect(
            Edge(area.Left, area.Width, left, gap, low: true), Edge(area.Top, area.Height, top, gap, low: true),
            Edge(area.Left, area.Width, right, gap, low: false), Edge(area.Top, area.Height, bottom, gap, low: false));
    }

    // Raster für mehrere Fenster, die letzte Reihe füllt die ganze Länge
    public static List<PixelRect> Tile(PixelRect area, int count, int gap)
    {
        var result = new List<PixelRect>(Math.Max(0, count));
        if (count <= 0)
            return result;
        var wide = area.Width >= area.Height;
        var across = (int)Math.Ceiling(Math.Sqrt(count));
        var lines = (int)Math.Ceiling(count / (double)across);
        for (var index = 0; index < count; index++)
        {
            var line = index / across;
            var inLine = line == lines - 1 ? count - line * across : across;
            var (from, to) = ((index % across) / (double)inLine, (index % across + 1) / (double)inLine);
            var (start, end) = (line / (double)lines, (line + 1) / (double)lines);
            var (left, top, right, bottom) = wide ? (from, start, to, end) : (start, from, end, to);
            result.Add(new PixelRect(
                Edge(area.Left, area.Width, left, gap, low: true), Edge(area.Top, area.Height, top, gap, low: true),
                Edge(area.Left, area.Width, right, gap, low: false), Edge(area.Top, area.Height, bottom, gap, low: false)));
        }
        return result;
    }

    // Unsichtbare Fensterränder ausgleichen
    public static PixelRect Compensate(PixelRect target, PixelRect window, PixelRect frame)
    {
        var (left, top) = (frame.Left - window.Left, frame.Top - window.Top);
        var (right, bottom) = (window.Right - frame.Right, window.Bottom - frame.Bottom);
        if (frame.IsEmpty || new[] { left, top, right, bottom }.Any(border => border is < 0 or > MaxBorder))
            return target;
        return new PixelRect(target.Left - left, target.Top - top, target.Right + right, target.Bottom + bottom);
    }

    // Fenster fester Größe in die Mitte der Zielfläche
    public static PixelRect Center(PixelRect target, int width, int height, PixelRect area)
    {
        var left = target.Left + (target.Width - width) / 2;
        var top = target.Top + (target.Height - height) / 2;
        return KeepInside(new PixelRect(left, top, left + width, top + height), area);
    }

    public static PixelRect KeepInside(PixelRect rect, PixelRect area)
    {
        var x = Math.Clamp(rect.Left, area.Left, Math.Max(area.Left, area.Right - rect.Width)) - rect.Left;
        var y = Math.Clamp(rect.Top, area.Top, Math.Max(area.Top, area.Bottom - rect.Height)) - rect.Top;
        return rect.Offset(x, y);
    }

    // Gleiche Lage auf einem anderen Bildschirm
    public static PixelRect Transfer(PixelRect window, PixelRect from, PixelRect to, double factor)
    {
        var width = Math.Min(to.Width, (int)Math.Round(window.Width * factor));
        var height = Math.Min(to.Height, (int)Math.Round(window.Height * factor));
        var x = from.Width <= 0 ? 0.5 : ((window.Left + window.Right) / 2.0 - from.Left) / from.Width;
        var y = from.Height <= 0 ? 0.5 : ((window.Top + window.Bottom) / 2.0 - from.Top) / from.Height;
        var left = (int)Math.Round(to.Left + x * to.Width - width / 2.0);
        var top = (int)Math.Round(to.Top + y * to.Height - height / 2.0);
        return KeepInside(new PixelRect(left, top, left + width, top + height), to);
    }

    private static (double Left, double Top, double Right, double Bottom) Share(SnapZone zone) => zone switch
    {
        SnapZone.Left => (0, 0, 0.5, 1),
        SnapZone.Right => (0.5, 0, 1, 1),
        SnapZone.Top => (0, 0, 1, 0.5),
        SnapZone.Bottom => (0, 0.5, 1, 1),
        SnapZone.TopLeft => (0, 0, 0.5, 0.5),
        SnapZone.TopRight => (0.5, 0, 1, 0.5),
        SnapZone.BottomLeft => (0, 0.5, 0.5, 1),
        SnapZone.BottomRight => (0.5, 0.5, 1, 1),
        SnapZone.LeftThird => (0, 0, 1 / 3.0, 1),
        SnapZone.MiddleThird => (1 / 3.0, 0, 2 / 3.0, 1),
        SnapZone.RightThird => (2 / 3.0, 0, 1, 1),
        SnapZone.LeftTwoThirds => (0, 0, 2 / 3.0, 1),
        SnapZone.RightTwoThirds => (1 / 3.0, 0, 1, 1),
        SnapZone.Center => (1 / 6.0, 1 / 12.0, 5 / 6.0, 11 / 12.0),
        _ => (0, 0, 1, 1),
    };

    // Zwischen zwei Fenstern liegt genau ein Abstand
    private static int Edge(int start, int length, double share, int gap, bool low)
    {
        var position = start + (int)Math.Round(length * share);
        if (share <= 0)
            return position + gap;
        if (share >= 1)
            return position - gap;
        return low ? position + gap - gap / 2 : position - gap / 2;
    }
}
