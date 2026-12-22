using NovaOS.Core.Apps;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class PinBoardTests : IDisposable
{
    private static readonly PinnedApp A = new("a", "A"), B = new("b", "B"), C = new("c", "C"), D = new("d", "D");
    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string Shape(IEnumerable<PinnedApp> pins) =>
        string.Join(' ', pins.Select(pin => pin.Apps is null ? pin.Id : $"{pin.Name}[{string.Join(',', pin.Apps.Select(app => app.Id))}]"));

    private static List<PinnedApp> Grouped() => PinBoard.Group([A, B, C, D], "c", "a", "Spiele", () => "1");

    [Fact]
    public void Dropping_an_app_on_another_makes_a_folder()
    {
        var pins = Grouped();
        Assert.Equal("Spiele[a,c] b d", Shape(pins));
        Assert.Equal("folder:1", pins[0].Id);
        Assert.True(pins[0].IsFolder);
        Assert.Equal("Spiele[a,c,d] b", Shape(PinBoard.Group(pins, "d", "folder:1", "egal")));
        Assert.Equal("A[a,b] c d", Shape(PinBoard.Group([A, B, C, D], "b", "a", "  ", () => "2")));
    }

    [Fact]
    public void Pointless_groupings_change_nothing()
    {
        var pins = Grouped();
        Assert.Equal(Shape(pins), Shape(PinBoard.Group(pins, "a", "a", "x")));
        Assert.Equal(Shape(pins), Shape(PinBoard.Group(pins, "c", "folder:1", "x")));
        Assert.Equal(Shape(pins), Shape(PinBoard.Group(pins, "fehlt", "b", "x")));
        Assert.Equal(Shape(pins), Shape(PinBoard.Group(pins, "b", "fehlt", "x")));
        Assert.Equal(Shape(pins), Shape(PinBoard.Group(pins, "folder:1", "b", "x")));
    }

    [Fact]
    public void An_app_can_move_from_one_folder_to_another_target()
    {
        var pins = PinBoard.Group(Grouped(), "c", "b", "Arbeit", () => "2");
        Assert.Equal("a Arbeit[b,c] d", Shape(pins));
    }

    [Fact]
    public void Folders_need_two_apps()
    {
        var pins = PinBoard.Group(Grouped(), "d", "folder:1", "");
        Assert.Equal("Spiele[a,d] c b", Shape(PinBoard.Ungroup(pins, "c")));
        Assert.Equal("a c b d", Shape(PinBoard.Ungroup(Grouped(), "c")));
        Assert.Equal("c b d", Shape(PinBoard.Remove(Grouped(), "a")));
        Assert.Equal("a c b d", Shape(PinBoard.Remove(Grouped(), "folder:1")));
        Assert.Equal("Spiele[a,c] d", Shape(PinBoard.Remove(Grouped(), "B")));
        Assert.Equal(Shape(Grouped()), Shape(PinBoard.Ungroup(Grouped(), "b")));
    }

    [Fact]
    public void Entries_are_sorted_on_both_levels()
    {
        Assert.Equal("b Spiele[a,c] d", Shape(PinBoard.Move(Grouped(), "folder:1", 1)));
        Assert.Equal("Spiele[a,c] d b", Shape(PinBoard.Move(Grouped(), "b", 99)));
        Assert.Equal("d Spiele[a,c] b", Shape(PinBoard.Move(Grouped(), "d", -5)));
        Assert.Equal(Shape(Grouped()), Shape(PinBoard.Move(Grouped(), "c", 0)));
        Assert.Equal("Spiele[c,a] b d", Shape(PinBoard.MoveInFolder(Grouped(), "folder:1", "c", 0)));
    }

    [Fact]
    public void Pinning_looks_inside_folders()
    {
        var pins = Grouped();
        Assert.True(PinBoard.Contains(pins, "C"));
        Assert.False(PinBoard.Contains(pins, "folder:1"));
        Assert.Equal("folder:1", PinBoard.FolderOf(pins, "c")!.Id);
        Assert.Null(PinBoard.FolderOf(pins, "b"));
        Assert.Equal(Shape(pins), Shape(PinBoard.Add(pins, "c", "C")));
        Assert.Equal("Spiele[a,c] b d e", Shape(PinBoard.Add(pins, "e", "E")));
        Assert.Equal(["a", "c", "b", "d"], PinBoard.Flatten(pins).Select(pin => pin.Id));
    }

    [Fact]
    public void Folder_names_are_tidied()
    {
        Assert.Equal("Meine Spiele", PinBoard.Rename(Grouped(), "folder:1", "  Meine \t Spiele ")[0].Name);
        Assert.Equal("Spiele", PinBoard.Rename(Grouped(), "folder:1", "   ")[0].Name);
        Assert.Equal("B", PinBoard.Rename(Grouped(), "b", "Neu")[1].Name);
        Assert.Equal(PinBoard.MaxName, PinBoard.Rename(Grouped(), "folder:1", new string('x', 90))[0].Name.Length);
    }

    [Fact]
    public void Damaged_lists_are_repaired()
    {
        PinnedApp?[] damaged =
        [
            A, null, new("", "Leer"), new("A", "Doppelt"), new("folder:x", "Kein Ordner"),
            new("folder:1", "Spiele", [B, new("folder:2", "Tief", [C]), new("a", "Doppelt"), C]),
            new("folder:3", "Einzeln", [D]), new("folder:4", "Leer", []), new("kein-ordner", "Falsch", [new("e", "E"), new("f", "F")]),
        ];
        Assert.Equal("a Spiele[b,c] d e f", Shape(PinBoard.Clean(damaged, folders: true)));
        Assert.Equal("a b c d e f", Shape(PinBoard.Clean(damaged, folders: false)));
        Assert.Empty(PinBoard.Clean(null, folders: true));
    }

    [Fact]
    public void Folders_and_categories_survive_a_restart()
    {
        var path = Path.Combine(_folder, "settings.json");
        using (var store = new SettingsStore(path))
        {
            store.Current.Launcher.Pinned = Grouped();
            store.Current.Launcher.Categories = Categories.Toggle(Categories.Add([], "Spiele"), "Spiele", "a");
            store.Current.Dock.Pinned = Grouped();
            store.Flush();
        }
        Assert.DoesNotContain("\"apps\": null", File.ReadAllText(path));
        using var again = new SettingsStore(path);
        Assert.Equal("Spiele[a,c] b d", Shape(again.Current.Launcher.Pinned));
        Assert.Equal("a c b d", Shape(again.Current.Dock.Pinned));
        Assert.True(Categories.Has(again.Current.Launcher.Categories, "spiele", "A"));
    }

    [Fact]
    public void Settings_from_the_first_version_still_load()
    {
        var path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, """{ "version": 1, "launcher": { "pinned": [ { "id": "a", "name": "A" }, { "id": "b", "name": "B" } ] } }""");
        using var store = new SettingsStore(path);
        Assert.Equal(SettingsOrigin.File, store.Origin);
        Assert.Equal("a b", Shape(store.Current.Launcher.Pinned));
        Assert.Empty(store.Current.Launcher.Categories);
        Assert.True(store.Current.Launcher.SearchFiles);
        Assert.False(store.Current.Notifications.Enabled);
    }

    [Fact]
    public void Categories_are_added_renamed_and_removed()
    {
        var list = Categories.Add(Categories.Add([], " Spiele "), "Arbeit");
        Assert.Equal(["Spiele", "Arbeit"], list.Select(category => category.Name));
        Assert.Equal(2, Categories.Add(list, "SPIELE").Count);
        Assert.Equal(2, Categories.Add(list, "  ").Count);

        list = Categories.Toggle(list, "spiele", "steam");
        list = Categories.Toggle(list, "Arbeit", "steam");
        list = Categories.Toggle(list, "Spiele", "epic");
        Assert.True(Categories.Has(list, "Spiele", "STEAM"));
        Assert.Equal(["steam", "epic"], Categories.Find(list, "Spiele")!.Apps);
        Assert.False(Categories.Has(Categories.Toggle(list, "Spiele", "Steam"), "Spiele", "steam"));
        Assert.False(Categories.Has(list, "Fehlt", "steam"));

        Assert.Equal(["Games", "Arbeit"], Categories.Rename(list, "Spiele", "Games").Select(category => category.Name));
        Assert.Equal(["Spiele", "Arbeit"], Categories.Rename(list, "Spiele", "arbeit").Select(category => category.Name));
        Assert.Equal(["SPIELE", "Arbeit"], Categories.Rename(list, "Spiele", "SPIELE").Select(category => category.Name));
        Assert.Equal(["Arbeit"], Categories.Remove(list, "SPIELE").Select(category => category.Name));
    }

    [Fact]
    public void Categories_are_limited_and_cleaned()
    {
        IReadOnlyList<AppCategory> many = [];
        for (var index = 0; index < 30; index++)
            many = Categories.Add(many, $"Kategorie {index}");
        Assert.Equal(Categories.MaxCount, many.Count);
        Assert.Equal(Categories.MaxName, Categories.CleanName(new string('k', 80))!.Length);

        AppCategory?[] damaged = [new("Spiele", ["a", "A", " ", "b"]), null, new("spiele", ["c"]), new(" ", ["d"]), new("Leer", null!)];
        var clean = Categories.Clean(damaged);
        Assert.Equal(["Spiele", "Leer"], clean.Select(category => category.Name));
        Assert.Equal(["a", "b"], clean[0].Apps);
        Assert.Empty(clean[1].Apps);
    }
}
