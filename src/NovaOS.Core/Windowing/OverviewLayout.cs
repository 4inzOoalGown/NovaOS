using NovaOS.Core.Layout;

namespace NovaOS.Core.Windowing;

public sealed record OverviewMetrics(int Gap, int Padding, int Header, int MaxPicture);

// Verkleinerte Fenster in Reihen gleicher Höhe
public static class OverviewLayout
{
    private const double MinAspect = 0.6, MaxAspect = 2.4, DefaultAspect = 1.6;

    public static double Aspect(int width, int height) =>
        width <= 0 || height <= 0 ? DefaultAspect : Math.Clamp(width / (double)height, MinAspect, MaxAspect);

    // Karten in der Reihenfolge der Fenster
    public static List<PixelRect> Arrange(int width, int height, IReadOnlyList<(int Width, int Height)> sizes, OverviewMetrics metrics)
    {
        var result = new List<PixelRect>(sizes.Count);
        if (sizes.Count == 0)
            return result;
        var aspects = sizes.Select(size => Aspect(size.Width, size.Height)).ToArray();
        var (rows, picture) = (new List<int> { sizes.Count }, 0.0);
        for (var count = 1; count <= sizes.Count; count++)
        {
            var split = Split(aspects, count);
            var fits = PictureHeight(width, height, aspects, split, metrics);
            if (fits > picture)
                (rows, picture) = (split, fits);
        }

        var size = Math.Max(1, (int)picture);
        var cardHeight = size + metrics.Header + 2 * metrics.Padding;
        var top = (height - rows.Count * cardHeight - (rows.Count - 1) * metrics.Gap) / 2;
        var index = 0;
        foreach (var count in rows)
        {
            var widths = aspects.Skip(index).Take(count).Select(aspect => Math.Max(1, (int)(size * aspect)) + 2 * metrics.Padding).ToArray();
            var left = (width - widths.Sum() - (count - 1) * metrics.Gap) / 2;
            foreach (var cardWidth in widths)
            {
                result.Add(new PixelRect(left, top, left + cardWidth, top + cardHeight));
                left += cardWidth + metrics.Gap;
            }
            index += count;
            top += cardHeight + metrics.Gap;
        }
        return result;
    }

    // Nächste Karte für die Pfeiltasten
    public static int Neighbor(IReadOnlyList<PixelRect> cards, int current, int columns, int rows)
    {
        if (cards.Count == 0)
            return -1;
        if (current < 0 || current >= cards.Count)
            return 0;
        if (columns != 0)
            return (current + Math.Sign(columns) + cards.Count) % cards.Count;
        if (rows == 0)
            return current;
        var from = cards[current];
        var (best, distance, offset) = (current, int.MaxValue, int.MaxValue);
        for (var index = 0; index < cards.Count; index++)
        {
            var card = cards[index];
            var away = rows > 0 ? card.Top - from.Bottom : from.Top - card.Bottom;
            if (away < 0)
                continue;
            var aside = Math.Abs(card.Left + card.Right - from.Left - from.Right);
            if (away < distance || (away == distance && aside < offset))
                (best, distance, offset) = (index, away, aside);
        }
        return best;
    }

    // Fenster je Reihe, nach Breite ausgeglichen
    private static List<int> Split(double[] aspects, int rows)
    {
        var share = aspects.Sum() / rows;
        var counts = new int[rows];
        var before = 0.0;
        foreach (var aspect in aspects)
        {
            counts[Math.Min(rows - 1, (int)((before + aspect / 2) / share))]++;
            before += aspect;
        }
        return counts.Where(count => count > 0).ToList();
    }

    private static double PictureHeight(int width, int height, double[] aspects, List<int> rows, OverviewMetrics metrics)
    {
        var fits = (height - (rows.Count + 1.0) * metrics.Gap) / rows.Count - metrics.Header - 2 * metrics.Padding;
        var index = 0;
        foreach (var count in rows)
        {
            var free = width - (count + 1.0) * metrics.Gap - 2.0 * metrics.Padding * count;
            fits = Math.Min(fits, free / aspects.Skip(index).Take(count).Sum());
            index += count;
        }
        return Math.Min(fits, metrics.MaxPicture);
    }
}
