using NovaOS.Core.Apps;
using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;

namespace NovaOS.UnitTests;

public sealed class AppTests : IDisposable
{
    private static readonly AppCatalog Catalog = new(
    [
        new("explorer-old", "Editor", @"C:\Windows\notepad.exe"),
        new(AppCatalog.ExplorerId, "Explorer"),
        new("chrome", "Chrome", @"C:\Chrome\chrome.exe"),
        new("chrome-work", "Chrome Arbeit", @"C:\Chrome\chrome.exe"),
        new("store!App", "Store"),
    ]);

    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static WindowInfo Window(int handle, string? exe = null, string? appId = null, string title = "Fenster") =>
        new() { Handle = handle, Title = title, ExePath = exe, AppId = appId };

    [Fact]
    public void Catalog_removes_duplicates_and_empty_entries()
    {
        var catalog = new AppCatalog([new("a", "A"), new("A", "A2"), new("", "B"), new("c", " "), new("d", "D", "x.exe"), new("e", "D", "X.EXE"), new("f", "D", "y.exe")]);
        Assert.Equal(["a", "d", "f"], catalog.Apps.Select(app => app.Id));
    }

    [Fact]
    public void Windows_are_matched_to_apps()
    {
        Assert.Equal("store!App", Catalog.Match(Window(1, @"C:\Windows\ApplicationFrameHost.exe", "STORE!app"))!.Id);
        Assert.Equal("explorer-old", Catalog.Match(Window(1, @"c:\windows\NOTEPAD.EXE"))!.Id);
        Assert.Equal(AppCatalog.ExplorerId, Catalog.Match(Window(1, @"C:\Windows\explorer.exe"))!.Id);
        Assert.Equal("chrome-work", Catalog.Match(Window(1, @"C:\Chrome\chrome.exe"), new HashSet<string> { "chrome-work" })!.Id);
        Assert.Null(Catalog.Match(Window(1, @"C:\Spiel\spiel.exe")));
        Assert.Null(Catalog.Match(Window(1)));
    }

    [Fact]
    public void Dock_shows_pinned_apps_first_and_groups_windows()
    {
        PinnedApp[] pinned = [new("chrome", "Chrome"), new("weg", "Deinstalliert")];
        WindowInfo[] windows = [Window(30, @"C:\Spiel\Spiel.exe"), Window(20, @"C:\Chrome\chrome.exe"), Window(10, @"C:\Chrome\chrome.exe"), Window(5, title: "Ohne Pfad")];
        var groups = DockComposer.Compose(pinned, windows, Catalog);
        Assert.Equal(["Chrome", "Deinstalliert", "Ohne Pfad", "Spiel"], groups.Select(group => group.Name));
        Assert.Equal([10, 20], groups[0].Windows.Select(window => (int)window.Handle));
        Assert.Empty(groups[1].Windows);
        Assert.Null(groups[1].App);
        Assert.Equal([true, true, false, false], groups.Select(group => group.IsPinned));
    }

    [Fact]
    public void Running_apps_keep_their_place()
    {
        var game = Window(30, @"C:\Spiel\Spiel.exe");
        var editor = Window(40, @"C:\Windows\notepad.exe");
        var first = DockComposer.Compose([], [game, editor], Catalog).Select(group => group.Key).ToArray();
        var newer = Window(1, @"C:\Neu\neu.exe");
        var second = DockComposer.Compose([], [newer, editor, game], Catalog, first).Select(group => group.Key).ToArray();
        Assert.Equal([.. first, @"C:\Neu\neu.exe"], second);
    }

    [Theory]
    [InlineData("a", 2, "bca")]
    [InlineData("c", 0, "cab")]
    [InlineData("b", 99, "acb")]
    [InlineData("b", -5, "bac")]
    [InlineData("x", 0, "abc")]
    public void Pinned_apps_can_be_reordered(string id, int index, string expected)
    {
        PinnedApp[] pinned = [new("a", "A"), new("b", "B"), new("c", "C")];
        Assert.Equal(expected, string.Concat(DockComposer.Reorder(pinned, id, index).Select(app => app.Id)));
    }

    [Fact]
    public void Only_real_application_windows_belong_in_the_dock()
    {
        var window = Window(1);
        Assert.True(WindowRules.BelongsInDock(window));
        Assert.False(WindowRules.BelongsInDock(window with { IsVisible = false }));
        Assert.False(WindowRules.BelongsInDock(window with { IsCloaked = true }));
        Assert.False(WindowRules.BelongsInDock(window with { Title = "" }));
        Assert.False(WindowRules.BelongsInDock(window with { IsToolWindow = true }));
        Assert.False(WindowRules.BelongsInDock(window with { HasOwner = true }));
        Assert.False(WindowRules.BelongsInDock(window with { CannotActivate = true }));
        Assert.False(WindowRules.BelongsInDock(window with { ClassName = "Progman" }));
        Assert.True(WindowRules.BelongsInDock(window with { HasOwner = true, IsAppWindow = true }));
        Assert.True(WindowRules.BelongsInDock(window with { IsMinimized = true }));
    }

    [Fact]
    public void Fullscreen_is_detected()
    {
        var monitor = new Core.Layout.PixelRect(0, 0, 1920, 1080);
        Assert.True(WindowRules.IsFullscreen(monitor, monitor, "UnrealWindow"));
        Assert.True(WindowRules.IsFullscreen(new(-8, -8, 1928, 1088), monitor, "Spiel"));
        Assert.False(WindowRules.IsFullscreen(new(0, 0, 1920, 1040), monitor, "Spiel"));
        Assert.False(WindowRules.IsFullscreen(monitor, monitor, "WorkerW"));
        Assert.False(WindowRules.IsFullscreen(default, default, "Spiel"));
    }

    [Fact]
    public void History_remembers_order_and_count()
    {
        var path = Path.Combine(_folder, "history.json");
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var history = new LaunchHistory(path);
        history.Add("a", start);
        history.Add("b", start.AddMinutes(1));
        history.Add("A", start.AddMinutes(2));

        var again = new LaunchHistory(path);
        Assert.Equal(["a", "b"], again.Recent());
        Assert.Equal(2, again.CountOf("a"));
        Assert.Equal(0, again.CountOf("c"));
        again.Clear();
        Assert.Empty(new LaunchHistory(path).Recent());
    }

    [Fact]
    public void History_is_limited_and_survives_damage()
    {
        var path = Path.Combine(_folder, "history.json");
        File.WriteAllText(path, "{ kaputt");
        var history = new LaunchHistory(path);
        for (var i = 0; i < 230; i++)
            history.Add($"app{i}", new DateTime(2026, 1, 1).AddMinutes(i));
        Assert.Equal(200, history.Recent().Count());
        Assert.Equal("app229", history.Recent().First());
    }
}
