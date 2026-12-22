using System.Globalization;

namespace NovaOS.Core.Layout;

// Abstand eines Widgets vom rechten und oberen Rand der freien Fläche
public readonly record struct WidgetPlace(double Right, double Top);

// Lage der Widgets auf dem Desktop
public static class WidgetLayout
{
    public const double Edge = 44, First = 36, Gap = 20;

    // Linke obere Ecke je Widget. Verschobene behalten ihren Platz, die übrigen stehen rechts untereinander.
    public static Dictionary<string, (double X, double Y)> Arrange(double width, double height,
        IReadOnlyList<(string Name, double Width, double Height)> widgets, IReadOnlyDictionary<string, WidgetPlace> saved)
    {
        var result = new Dictionary<string, (double, double)>();
        var (right, top, column) = (Edge, First, 0.0);
        foreach (var (name, widgetWidth, widgetHeight) in widgets)
        {
            if (saved.TryGetValue(name, out var place))
            {
                result[name] = Clamp(width, height, width - place.Right - widgetWidth, place.Top, widgetWidth, widgetHeight);
                continue;
            }
            if (top > First && top + widgetHeight > height - Gap)
                (right, top, column) = (right + column + Gap, First, 0);
            result[name] = Clamp(width, height, width - right - widgetWidth, top, widgetWidth, widgetHeight);
            top += widgetHeight + Gap;
            column = Math.Max(column, widgetWidth);
        }
        return result;
    }

    public static WidgetPlace PlaceOf(double width, double x, double y, double widgetWidth) => new(Math.Round(width - x - widgetWidth), Math.Round(y));

    public static (double X, double Y) Clamp(double width, double height, double x, double y, double widgetWidth, double widgetHeight) =>
        (Math.Clamp(x, 0, Math.Max(0, width - widgetWidth)), Math.Clamp(y, 0, Math.Max(0, height - widgetHeight)));
}

public static class ByteRate
{
    // Bytes je Sekunde in lesbarer Größe
    public static string Format(double bytes, CultureInfo culture)
    {
        var bits = Math.Max(0, bytes);
        return bits switch
        {
            < 1000 => string.Create(culture, $"{bits:0} B/s"),
            < 1000 * 1024.0 => string.Create(culture, $"{bits / 1024:0} KB/s"),
            < 1000 * 1024.0 * 1024 => string.Create(culture, $"{bits / 1024 / 1024:0.0} MB/s"),
            _ => string.Create(culture, $"{bits / 1024 / 1024 / 1024:0.00} GB/s"),
        };
    }
}
