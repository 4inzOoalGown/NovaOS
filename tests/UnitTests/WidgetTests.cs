using System.Globalization;
using NovaOS.Core.Layout;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class WidgetTests
{
    private static readonly (string, double, double)[] Widgets = [("clock", 300, 110), ("status", 270, 150), ("calendar", 270, 300), ("notes", 270, 180)];

    [Fact]
    public void Widgets_stand_in_a_column_at_the_right_edge()
    {
        var places = WidgetLayout.Arrange(1920, 1016, Widgets, new Dictionary<string, WidgetPlace>());
        Assert.Equal((1576, 36), places["clock"]);
        Assert.Equal((1606, 166), places["status"]);
        Assert.Equal((1606, 336), places["calendar"]);
        Assert.Equal((1606, 656), places["notes"]);
    }

    [Fact]
    public void A_second_column_opens_when_the_first_is_full()
    {
        var places = WidgetLayout.Arrange(1366, 700, Widgets, new Dictionary<string, WidgetPlace>());
        Assert.Equal(36, places["notes"].Y);
        Assert.True(places["notes"].X + 270 <= places["status"].X - WidgetLayout.Gap + 0.01);
        Assert.All(places.Values, place => Assert.True(place.X >= 0 && place.Y >= 0));
    }

    [Fact]
    public void Moved_widgets_keep_their_distance_from_the_right_edge()
    {
        var saved = new Dictionary<string, WidgetPlace> { ["status"] = new(500, 400) };
        Assert.Equal((1150, 400), WidgetLayout.Arrange(1920, 1016, Widgets, saved)["status"]);
        Assert.Equal((510, 400), WidgetLayout.Arrange(1280, 720, Widgets, saved)["status"]);
        Assert.Equal((1606, 166), WidgetLayout.Arrange(1920, 1016, Widgets, saved)["calendar"]);
        Assert.Equal(new WidgetPlace(500, 400), WidgetLayout.PlaceOf(1920, 1150, 400, 270));
    }

    [Fact]
    public void Widgets_never_leave_the_screen()
    {
        var saved = new Dictionary<string, WidgetPlace> { ["status"] = new(-900, -50), ["calendar"] = new(5000, 5000), ["notes"] = new(10, 900) };
        var places = WidgetLayout.Arrange(1280, 720, Widgets, saved);
        Assert.Equal((1010, 0), places["status"]);
        Assert.Equal((0, 420), places["calendar"]);
        Assert.Equal((1000, 540), places["notes"]);
        Assert.Equal((0, 0), WidgetLayout.Clamp(200, 100, 50, 50, 270, 180));
    }

    [Fact]
    public void Icons_stay_clear_of_widgets()
    {
        var grid = new DesktopGrid(980, 530, 98, 106);
        var covered = grid.Covered([(0, 0, 150, 100), (900, 400, 500, 500), (-50, 300, 40, 40), (2000, 0, 50, 50), (300, 300, 0, 50)]);
        Assert.Equal([new GridCell(0, 0), new GridCell(1, 0), new GridCell(9, 3), new GridCell(9, 4)], covered.OrderBy(cell => cell.Column).ThenBy(cell => cell.Row));

        var keys = Enumerable.Range(0, 12).Select(index => $"datei{index}").ToArray();
        var cells = grid.Arrange(keys, blocked: covered);
        Assert.DoesNotContain(cells.Values, covered.Contains);
        Assert.Equal(new GridCell(0, 1), cells["datei0"]);
        Assert.Equal(12, cells.Values.Distinct().Count());

        var saved = new Dictionary<string, GridCell> { ["datei0"] = new(1, 0), ["datei1"] = new(5, 2) };
        cells = grid.Arrange(keys, saved, covered);
        Assert.NotEqual(new GridCell(1, 0), cells["datei0"]);
        Assert.Equal(new GridCell(5, 2), cells["datei1"]);

        var moved = grid.Move(cells, ["datei1"], 4, 1, covered);
        Assert.DoesNotContain(moved["datei1"], covered);
        Assert.Empty(grid.Covered([]));
    }

    [Theory]
    [InlineData(0, "0 B/s")]
    [InlineData(-5, "0 B/s")]
    [InlineData(999, "999 B/s")]
    [InlineData(1000, "1 KB/s")]
    [InlineData(524288, "512 KB/s")]
    [InlineData(1258291, "1,2 MB/s")]
    [InlineData(104857600, "100,0 MB/s")]
    [InlineData(2147483648, "2,00 GB/s")]
    public void Transfer_rates_are_readable(double bytes, string text) => Assert.Equal(text, ByteRate.Format(bytes, CultureInfo.GetCultureInfo("de-DE")));

    [Fact]
    public void Widget_settings_survive_and_are_tidied()
    {
        var desktop = new DesktopSettings();
        var changes = new List<string?>();
        desktop.PropertyChanged += (_, change) => changes.Add(change.PropertyName);
        desktop.SetWidgetPlace("notes", new WidgetPlace(100, 200));
        desktop.SetWidgetPlace("clock", new WidgetPlace(1, 2));
        desktop.SetWidgetPlace("clock", null);
        Assert.Equal(new WidgetPlace(100, 200), Assert.Single(desktop.WidgetPlaces).Value);
        Assert.Equal(3, changes.Count(name => name == nameof(DesktopSettings.WidgetPlaces)));

        var settings = new NovaSettings { Desktop = { Notes = new string('n', 9000), WidgetPlaces = null! } };
        settings.Normalize();
        Assert.Equal(DesktopSettings.MaxNotes, settings.Desktop.Notes.Length);
        Assert.Empty(settings.Desktop.WidgetPlaces);
        Assert.False(settings.Desktop.ShowCalendar || settings.Desktop.ShowNetwork || settings.Desktop.ShowNotes);
        Assert.True(settings.Desktop.ShowClock && settings.Desktop.ShowStatus);
    }
}
