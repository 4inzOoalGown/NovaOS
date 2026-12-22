using NovaOS.Core.Layout;
using NovaOS.Core.Settings;
using NovaOS.Core.Time;

namespace NovaOS.UnitTests;

public sealed class LayoutTests
{
    private static readonly PixelRect Screen = new(0, 0, 1920, 1080);

    [Theory]
    [InlineData(DockEdge.Bottom, 0, 1016, 1920, 1080)]
    [InlineData(DockEdge.Top, 0, 0, 1920, 64)]
    [InlineData(DockEdge.Left, 0, 0, 64, 1080)]
    [InlineData(DockEdge.Right, 1856, 0, 1920, 1080)]
    public void Strip_lies_on_its_edge(DockEdge edge, int left, int top, int right, int bottom) =>
        Assert.Equal(new PixelRect(left, top, right, bottom), DockLayout.Strip(Screen, edge, 56, 1));

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.25)]
    public void Window_stays_inside_the_strip_at_every_scale(double scale)
    {
        var screen = new PixelRect(-3840, 120, 0, 2280);
        foreach (var edge in Enum.GetValues<DockEdge>())
        {
            var strip = DockLayout.Strip(screen, edge, 56, scale);
            var window = DockLayout.Window(strip, edge, scale);
            Assert.True(screen.Covers(strip));
            Assert.True(strip.Covers(window));
            var thickness = edge is DockEdge.Left or DockEdge.Right ? window.Width : window.Height;
            Assert.InRange(thickness, 56 * scale - 1, 56 * scale + 1);

            var hidden = DockLayout.Hidden(window, screen, edge, scale);
            var visible = edge switch
            {
                DockEdge.Top => hidden.Bottom - screen.Top,
                DockEdge.Left => hidden.Right - screen.Left,
                DockEdge.Right => screen.Right - hidden.Left,
                _ => screen.Bottom - hidden.Top,
            };
            Assert.InRange(visible, 1, 6);
            Assert.Equal((window.Width, window.Height), (hidden.Width, hidden.Height));

            var rest = DockLayout.Remaining(screen, window, edge);
            Assert.True(screen.Covers(rest));
            Assert.True(rest.Width > 0 && rest.Height > 0 && rest != screen);
        }
    }

    [Theory]
    [InlineData(-500)]
    [InlineData(0)]
    [InlineData(960)]
    [InlineData(5000)]
    public void Flyouts_stay_on_the_screen(int anchor)
    {
        foreach (var edge in Enum.GetValues<DockEdge>())
        {
            var dock = DockLayout.Window(DockLayout.Strip(Screen, edge, 56, 1), edge, 1);
            var flyout = DockLayout.Flyout(dock, Screen, edge, anchor, 640, 700, 1);
            Assert.True(Screen.Covers(flyout));
            Assert.Equal((640, 700), (flyout.Width, flyout.Height));
            var overlaps = flyout.Left < dock.Right && dock.Left < flyout.Right && flyout.Top < dock.Bottom && dock.Top < flyout.Bottom;
            Assert.False(overlaps);
        }
    }

    [Fact]
    public void Icons_fill_columns_from_top_to_bottom()
    {
        var grid = new DesktopGrid(300, 250, 100, 100);
        Assert.Equal((3, 2), (grid.Columns, grid.Rows));
        var cells = grid.Arrange(["a", "b", "c"]);
        Assert.Equal([new(0, 0), new(0, 1), new(1, 0)], cells.Values);
        Assert.Equal((100, 0), grid.Position(cells["c"]));
        Assert.Equal(new GridCell(2, 1), grid.CellAt(9999, 9999));
    }

    [Fact]
    public void Saved_places_are_kept_when_possible()
    {
        var grid = new DesktopGrid(300, 200, 100, 100);
        var saved = new Dictionary<string, GridCell> { ["b"] = new(2, 1), ["c"] = new(2, 1), ["d"] = new(9, 0), ["e"] = new(-1, 0) };
        var cells = grid.Arrange(["a", "b", "c", "d", "e"], saved);
        Assert.Equal(new GridCell(2, 1), cells["b"]);
        Assert.Equal(5, cells.Values.Distinct().Count());
        Assert.All(cells.Values, cell => Assert.InRange(cell.Column, 0, 2));
    }

    [Fact]
    public void Too_many_icons_never_share_a_place()
    {
        var grid = new DesktopGrid(200, 200, 100, 100);
        var cells = grid.Arrange(Enumerable.Range(0, 50).Select(i => $"{i}"));
        Assert.Equal(50, cells.Values.Distinct().Count());
        var moved = grid.Move(cells, ["0", "1"], 1, 1);
        Assert.Equal(50, moved.Values.Distinct().Count());
    }

    [Fact]
    public void Several_icons_move_together()
    {
        var grid = new DesktopGrid(500, 500, 100, 100);
        var current = new Dictionary<string, GridCell> { ["a"] = new(0, 0), ["b"] = new(0, 1), ["c"] = new(2, 1) };
        var moved = grid.Move(current, ["a", "b", "fehlt"], 2, 0);
        Assert.Equal(new GridCell(2, 0), moved["a"]);
        Assert.Equal(new GridCell(2, 2), moved["b"]);
        Assert.Equal(new GridCell(2, 1), moved["c"]);
    }

    [Fact]
    public void Tiny_screens_do_not_break_the_grid()
    {
        var grid = new DesktopGrid(1, 1, 100, 100);
        Assert.Equal((1, 1), (grid.Columns, grid.Rows));
        Assert.Equal(3, grid.Arrange(["a", "b", "c"]).Values.Distinct().Count());
    }

    [Fact]
    public void Calendar_starts_on_the_right_weekday()
    {
        var today = new DateOnly(2026, 12, 22);
        var monday = MonthGrid.Build(2026, 12, DayOfWeek.Monday, today);
        Assert.Equal(42, monday.Length);
        Assert.Equal(new DateOnly(2026, 11, 30), monday[0].Date);
        Assert.Equal(today, Assert.Single(monday, day => day.IsToday).Date);
        Assert.Equal(31, monday.Count(day => day.InMonth));
        Assert.Equal(new DateOnly(2026, 11, 29), MonthGrid.Build(2026, 12, DayOfWeek.Sunday, today)[0].Date);
        Assert.Equal(29, MonthGrid.Build(2028, 2, DayOfWeek.Monday, today).Count(day => day.InMonth));
    }
}
