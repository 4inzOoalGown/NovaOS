using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;

namespace NovaOS.UnitTests;

public sealed class WindowTests
{
    private static readonly PixelRect Area = new(0, 0, 1920, 1040);
    private static readonly PixelRect Second = new(1920, 90, 3520, 950);
    private static readonly OverviewMetrics Metrics = new(Gap: 20, Padding: 8, Header: 30, MaxPicture: 520);

    [Theory]
    [InlineData(8, 956, 964)]
    [InlineData(5, 958, 963)]
    [InlineData(0, 960, 960)]
    public void Halves_leave_exactly_one_gap(int gap, int leftEnd, int rightStart)
    {
        var left = SnapLayout.Place(Area, SnapZone.Left, gap);
        var right = SnapLayout.Place(Area, SnapZone.Right, gap);
        Assert.Equal(new PixelRect(gap, gap, leftEnd, 1040 - gap), left);
        Assert.Equal(new PixelRect(rightStart, gap, 1920 - gap, 1040 - gap), right);
        Assert.Equal(gap, right.Left - left.Right);
    }

    [Fact]
    public void Every_zone_stays_inside_the_work_area()
    {
        foreach (var area in new[] { Area, Second, new PixelRect(-2560, -300, 0, 1140), new PixelRect(0, 0, 1080, 1880) })
            foreach (var gap in new[] { 0, 7, 24 })
                foreach (var zone in Enum.GetValues<SnapZone>())
                {
                    var rect = SnapLayout.Place(area, zone, gap);
                    Assert.True(area.Covers(rect), $"{zone} {gap}");
                    Assert.True(rect.Width > 200 && rect.Height > 200, $"{zone} {gap}");
                }
    }

    [Fact]
    public void Thirds_and_quarters_fill_the_area_without_overlap()
    {
        foreach (var zones in new[]
        {
            new[] { SnapZone.LeftThird, SnapZone.MiddleThird, SnapZone.RightThird },
            [SnapZone.LeftTwoThirds, SnapZone.RightThird],
            [SnapZone.LeftThird, SnapZone.RightTwoThirds],
            [SnapZone.TopLeft, SnapZone.TopRight, SnapZone.BottomLeft, SnapZone.BottomRight],
            [SnapZone.Top, SnapZone.Bottom],
        })
        {
            var rects = zones.Select(zone => SnapLayout.Place(Second, zone, 8)).ToArray();
            AssertNoOverlap(rects);
            Assert.Equal(Second.Left + 8, rects.Min(rect => rect.Left));
            Assert.Equal(Second.Right - 8, rects.Max(rect => rect.Right));
            Assert.Equal(Second.Top + 8, rects.Min(rect => rect.Top));
            Assert.Equal(Second.Bottom - 8, rects.Max(rect => rect.Bottom));
        }
        Assert.Equal(8, SnapLayout.Place(Second, SnapZone.MiddleThird, 8).Left - SnapLayout.Place(Second, SnapZone.LeftThird, 8).Right);
        Assert.Equal(SnapLayout.Place(Second, SnapZone.RightThird, 8).Left, SnapLayout.Place(Second, SnapZone.LeftTwoThirds, 8).Right + 8);
    }

    [Fact]
    public void Maximize_uses_the_whole_area() => Assert.Equal(Second, SnapLayout.Place(Second, SnapZone.Maximize, 12));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(9)]
    [InlineData(14)]
    public void Tiles_cover_the_area_evenly(int count)
    {
        foreach (var area in new[] { Area, new PixelRect(0, 0, 1080, 1880) })
        {
            var tiles = SnapLayout.Tile(area, count, 8);
            Assert.Equal(count, tiles.Count);
            Assert.All(tiles, tile => Assert.True(area.Covers(tile) && tile.Width > 100 && tile.Height > 100));
            AssertNoOverlap(tiles);
            var free = (long)area.Width * area.Height - tiles.Sum(tile => (long)tile.Width * tile.Height);
            Assert.InRange(free, 0, (long)area.Width * area.Height / 8);
        }
        Assert.Empty(SnapLayout.Tile(Area, 0, 8));
    }

    [Fact]
    public void Two_windows_lie_side_by_side_on_wide_and_stacked_on_tall_screens()
    {
        var wide = SnapLayout.Tile(Area, 2, 8);
        Assert.Equal(wide[0].Top, wide[1].Top);
        Assert.True(wide[0].Right < wide[1].Left);
        var tall = SnapLayout.Tile(new PixelRect(0, 0, 1080, 1880), 2, 8);
        Assert.Equal(tall[0].Left, tall[1].Left);
        Assert.True(tall[0].Bottom < tall[1].Top);
    }

    [Fact]
    public void Invisible_borders_are_compensated()
    {
        var target = new PixelRect(8, 8, 956, 1032);
        var window = new PixelRect(100, 100, 900, 700);
        var frame = new PixelRect(107, 100, 893, 693);
        Assert.Equal(new PixelRect(1, 8, 963, 1039), SnapLayout.Compensate(target, window, frame));
        Assert.Equal(target, SnapLayout.Compensate(target, window, window));
        Assert.Equal(target, SnapLayout.Compensate(target, window, default));
        Assert.Equal(target, SnapLayout.Compensate(target, window, new PixelRect(300, 300, 500, 500)));
    }

    [Fact]
    public void Fixed_size_windows_are_centred_and_kept_on_screen()
    {
        var zone = SnapLayout.Place(Area, SnapZone.Left, 8);
        Assert.Equal(new PixelRect(282, 370, 682, 670), SnapLayout.Center(zone, 400, 300, Area));
        var large = SnapLayout.Center(SnapLayout.Place(Area, SnapZone.TopRight, 8), 1400, 300, Area);
        Assert.Equal(1920, large.Right);
        Assert.Equal(1400, large.Width);
        Assert.Equal(new PixelRect(0, 0, 2500, 1200), SnapLayout.KeepInside(new PixelRect(-40, 30, 2460, 1230), Area));
    }

    [Fact]
    public void Windows_keep_their_place_on_another_screen()
    {
        var window = new PixelRect(560, 220, 1360, 820);
        var moved = SnapLayout.Transfer(window, Area, Second, 1);
        Assert.Equal((800, 600), (moved.Width, moved.Height));
        Assert.Equal((Second.Left + Second.Right) / 2, (moved.Left + moved.Right) / 2);
        Assert.Equal((Second.Top + Second.Bottom) / 2, (moved.Top + moved.Bottom) / 2);

        var scaled = SnapLayout.Transfer(window, Area, Second, 1.5);
        Assert.Equal((1200, 860), (scaled.Width, scaled.Height));
        Assert.True(Second.Covers(scaled));

        var corner = SnapLayout.Transfer(new PixelRect(1500, 700, 1920, 1040), Area, Second, 1);
        Assert.True(Second.Covers(corner));
        Assert.Equal(Second.Right, corner.Right);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(13)]
    [InlineData(30)]
    public void Overview_shows_every_window_in_order(int count)
    {
        var sizes = Enumerable.Range(0, count).Select(index => (index % 3) switch { 0 => (1920, 1040), 1 => (800, 600), _ => (420, 900) }).ToArray();
        foreach (var (width, height) in new[] { (1920, 1016), (1600, 836), (1080, 1880) })
        {
            var cards = OverviewLayout.Arrange(width, height, sizes, Metrics);
            Assert.Equal(count, cards.Count);
            Assert.All(cards, card => Assert.True(new PixelRect(0, 0, width, height).Covers(card), $"{count} in {width}x{height}: {card}"));
            AssertNoOverlap(cards);
            for (var index = 1; index < count; index++)
                Assert.True(cards[index].Top > cards[index - 1].Top || cards[index].Left > cards[index - 1].Right);
            Assert.Single(cards.Select(card => card.Height).Distinct());
            Assert.True(cards[0].Height - Metrics.Header - 2 * Metrics.Padding <= Metrics.MaxPicture);
        }
    }

    [Fact]
    public void Overview_keeps_the_shape_of_each_window()
    {
        var cards = OverviewLayout.Arrange(1920, 1016, [(1600, 900), (500, 1000)], Metrics);
        double Shape(PixelRect card) => (card.Width - 2.0 * Metrics.Padding) / (card.Height - Metrics.Header - 2.0 * Metrics.Padding);
        Assert.InRange(Shape(cards[0]), 1.74, 1.79);
        Assert.InRange(Shape(cards[1]), 0.58, 0.62);
        Assert.Empty(OverviewLayout.Arrange(1920, 1016, [], Metrics));
        Assert.Equal(1.6, OverviewLayout.Aspect(0, 0));
    }

    [Fact]
    public void Arrow_keys_move_through_the_overview()
    {
        var sizes = Enumerable.Repeat((1600, 900), 7).ToArray();
        var cards = OverviewLayout.Arrange(1920, 1016, sizes, Metrics);
        var rows = cards.GroupBy(card => card.Top).Select(row => row.Count()).ToArray();
        Assert.True(rows.Length > 1);

        Assert.Equal(1, OverviewLayout.Neighbor(cards, 0, 1, 0));
        Assert.Equal(6, OverviewLayout.Neighbor(cards, 0, -1, 0));
        Assert.Equal(0, OverviewLayout.Neighbor(cards, 6, 1, 0));
        var below = OverviewLayout.Neighbor(cards, 0, 0, 1);
        Assert.True(cards[below].Top > cards[0].Top);
        Assert.Equal(cards[rows[0]].Top, cards[below].Top);
        Assert.Equal(0, OverviewLayout.Neighbor(cards, below, 0, -1) / rows[0]);
        Assert.Equal(0, OverviewLayout.Neighbor(cards, 0, 0, -1));
        Assert.Equal(6, OverviewLayout.Neighbor(cards, 6, 0, 1));
        Assert.Equal(0, OverviewLayout.Neighbor(cards, -1, 1, 0));
        Assert.Equal(-1, OverviewLayout.Neighbor([], 0, 1, 0));
    }

    [Fact]
    public void Show_desktop_minimizes_first_and_restores_afterwards()
    {
        WindowInfo[] open = [Window(1), Window(2, minimized: true), Window(3)];
        Assert.False(ShowDesktop.ShouldRestore(open, []));
        Assert.Equal([1, 3], ShowDesktop.ToMinimize(open));

        WindowInfo[] hidden = [Window(1, minimized: true), Window(2, minimized: true), Window(3, minimized: true)];
        Assert.True(ShowDesktop.ShouldRestore(hidden, [1, 3]));
        Assert.Equal([3, 1], ShowDesktop.ToRestore(hidden, [1, 3]));

        WindowInfo[] changed = [Window(4), .. hidden];
        Assert.False(ShowDesktop.ShouldRestore(changed, [1, 3]));
        Assert.False(ShowDesktop.ShouldRestore([Window(2, minimized: true)], [1, 3]));
        Assert.Equal([3], ShowDesktop.ToRestore([Window(3, minimized: true)], [1, 3]));
    }

    [Fact]
    public void Windows_that_refuse_do_not_block_the_way_back()
    {
        WindowInfo[] windows = [Window(1, minimized: true), Window(2)];
        Assert.False(ShowDesktop.ShouldRestore(windows, [1]));
        Assert.True(ShowDesktop.ShouldRestore(windows, [1], refused: [2]));
        Assert.False(ShowDesktop.ShouldRestore([.. windows, Window(3)], [1], refused: [2]));
        Assert.False(ShowDesktop.ShouldRestore([Window(1), Window(2)], [1], refused: [2]));
    }

    [Fact]
    public void Key_combinations_match_the_settings()
    {
        Assert.Equal(new KeyChord(true, true, false, 0x20), KeyChord.Of(LauncherKey.CtrlAltSpace));
        Assert.Equal(new KeyChord(false, true, false, 0x20), KeyChord.Of(LauncherKey.AltSpace));
        Assert.Null(KeyChord.Of(LauncherKey.None));
        Assert.Equal(new KeyChord(true, true, false, 0x57), KeyChord.Of(OverviewKey.CtrlAltW));
        Assert.Null(KeyChord.Of(OverviewKey.None));
        Assert.Equal(new KeyChord(true, true, false, 0x44), KeyChord.Of(DockKey.CtrlAltD));
        Assert.Null(KeyChord.Of(DockKey.None));
        Assert.All(Enum.GetValues<OverviewKey>(), key => Assert.NotEqual(KeyChord.Of(LauncherKey.CtrlAltSpace), KeyChord.Of(key)));
    }

    [Fact]
    public void Every_zone_has_a_name_in_both_languages()
    {
        foreach (var language in new[] { "de", "en" })
            Assert.All(Enum.GetValues<SnapZone>(), zone => Assert.True(Texts.All(language).ContainsKey($"snap.{zone.ToString().ToLowerInvariant()}"), zone.ToString()));
    }

    [Fact]
    public void Each_screen_can_have_its_own_wallpaper()
    {
        var desktop = new DesktopSettings { Wallpaper = DesktopSettings.WallpaperNight };
        var changes = new List<string?>();
        desktop.PropertyChanged += (_, change) => changes.Add(change.PropertyName);
        Assert.Equal(DesktopSettings.WallpaperNight, desktop.WallpaperFor(@"\\.\DISPLAY2"));

        desktop.SetWallpaperFor(@"\\.\DISPLAY2", DesktopSettings.WallpaperDay);
        Assert.Equal(DesktopSettings.WallpaperDay, desktop.WallpaperFor(@"\\.\DISPLAY2"));
        Assert.Equal(DesktopSettings.WallpaperNight, desktop.WallpaperFor(@"\\.\DISPLAY1"));
        desktop.SetWallpaperFor(@"\\.\DISPLAY2", null);
        Assert.Equal(DesktopSettings.WallpaperNight, desktop.WallpaperFor(@"\\.\DISPLAY2"));
        Assert.Equal([nameof(DesktopSettings.Wallpapers), nameof(DesktopSettings.Wallpapers)], changes);
    }

    private static WindowInfo Window(nint handle, bool minimized = false) => new() { Handle = handle, Title = "Fenster", IsMinimized = minimized };

    private static void AssertNoOverlap(IReadOnlyList<PixelRect> rects)
    {
        for (var first = 0; first < rects.Count; first++)
            for (var second = first + 1; second < rects.Count; second++)
                Assert.False(rects[first].Intersects(rects[second]), $"{rects[first]} und {rects[second]}");
    }
}
