namespace NovaOS.Core.Layout;

// Anordnung der Desktop-Icons in Spalten von oben nach unten
public sealed class DesktopGrid(double width, double height, double cellWidth, double cellHeight)
{
    public int Columns { get; } = Math.Max(1, (int)(width / cellWidth));
    public int Rows { get; } = Math.Max(1, (int)(height / cellHeight));

    public GridCell CellAt(double x, double y) =>
        new(Math.Clamp((int)(x / cellWidth), 0, Columns - 1), Math.Clamp((int)(y / cellHeight), 0, Rows - 1));

    public (double X, double Y) Position(GridCell cell) => (cell.Column * cellWidth, cell.Row * cellHeight);

    // Gespeicherte Plätze zuerst
    public Dictionary<string, GridCell> Arrange(IEnumerable<string> keys, IReadOnlyDictionary<string, GridCell>? saved = null)
    {
        var result = new Dictionary<string, GridCell>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<GridCell>();
        var open = new List<string>();
        foreach (var key in keys)
        {
            if (saved is not null && saved.TryGetValue(key, out var cell) && IsInside(cell) && used.Add(cell))
                result[key] = cell;
            else
                open.Add(key);
        }
        foreach (var key in open)
        {
            var cell = FreeFrom(new GridCell(0, 0), used);
            used.Add(cell);
            result[key] = cell;
        }
        return result;
    }

    // Mehrere Symbole verschieben
    public Dictionary<string, GridCell> Move(IReadOnlyDictionary<string, GridCell> current, IReadOnlyCollection<string> moved, int columns, int rows)
    {
        var result = new Dictionary<string, GridCell>(current, StringComparer.OrdinalIgnoreCase);
        var set = new HashSet<string>(moved, StringComparer.OrdinalIgnoreCase);
        var used = current.Where(pair => !set.Contains(pair.Key)).Select(pair => pair.Value).ToHashSet();
        foreach (var key in moved)
        {
            if (!current.TryGetValue(key, out var from))
                continue;
            var wanted = new GridCell(Math.Clamp(from.Column + columns, 0, Columns - 1), Math.Clamp(from.Row + rows, 0, Rows - 1));
            var cell = FreeFrom(wanted, used);
            used.Add(cell);
            result[key] = cell;
        }
        return result;
    }

    private bool IsInside(GridCell cell) =>
        cell.Column >= 0 && cell.Column < Columns && cell.Row >= 0 && cell.Row < Rows;

    // Notfalls in unsichtbaren Spalten
    private GridCell FreeFrom(GridCell start, HashSet<GridCell> used)
    {
        var total = Columns * Rows;
        var first = start.Column * Rows + start.Row;
        for (var step = 0; step < total; step++)
        {
            var index = (first + step) % total;
            var cell = new GridCell(index / Rows, index % Rows);
            if (!used.Contains(cell))
                return cell;
        }
        for (var index = total; ; index++)
        {
            var cell = new GridCell(index / Rows, index % Rows);
            if (!used.Contains(cell))
                return cell;
        }
    }
}
