using System.Text;
using NovaOS.Core.Apps;
using NovaOS.Core.Changes;
using NovaOS.Core.Gaming;

namespace NovaOS.UnitTests;

public sealed class GamingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string At(params string[] parts) => Path.Combine([_root, .. parts]);

    private string Write(string content, params string[] parts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(At(parts))!);
        File.WriteAllText(At(parts), content);
        return At(parts);
    }

    private static string Manifest(string id, string name, string folder, int state = 4) =>
        $$""" "AppState" { "appid" "{{id}}" "name" "{{name}}" "StateFlags" "{{state}}" "installdir" "{{folder}}" } """;

    [Fact]
    public void Vdf_reads_nesting_comments_and_escapes()
    {
        var node = Vdf.Parse("// Kopf\n\"A\" { \"b\" \"C:\\\\Spiele \\\"x\\\"\" \"c\"\n{ \"d\" \"1\" } }");
        Assert.Equal("C:\\Spiele \"x\"", node["a", "B"]!.Text);
        Assert.Equal("1", node["A", "c", "d"]!.Text);
        Assert.Null(node["A", "fehlt", "d"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("}}}")]
    [InlineData("{")]
    [InlineData("\"a\" {")]
    [InlineData("\"a\" \"b")]
    [InlineData("\"a\\")]
    public void Damaged_vdf_does_not_fail(string text) => Assert.NotNull(Vdf.Parse(text));

    [Fact]
    public void Deep_vdf_is_cut_off() => Assert.NotNull(Vdf.Parse(string.Concat(Enumerable.Repeat("\"a\"{", 100_000))));

    [Fact]
    public void Steam_games_are_found_in_all_libraries()
    {
        var second = At("zweite");
        Write($$""" "libraryfolders" { "0" { "path" "{{At("steam").Replace(@"\", @"\\")}}" } "1" { "path" "{{second.Replace(@"\", @"\\")}}" } "2" { "path" "relativ" } } """, "steam", "steamapps", "libraryfolders.vdf");
        Write(Manifest("10", "Spiel Eins", "eins"), "steam", "steamapps", "appmanifest_10.acf");
        Write(Manifest("20", "Spiel Zwei", "zwei", 6), "zweite", "steamapps", "appmanifest_20.acf");
        Write(Manifest("30", "Nicht fertig", "drei", 1026), "zweite", "steamapps", "appmanifest_30.acf");
        Write(Manifest("228980", "Steamworks Common Redistributables", "x"), "steam", "steamapps", "appmanifest_228980.acf");
        Write(Manifest("40 & calc", "Böse", "x"), "steam", "steamapps", "appmanifest_40.acf");
        Write(Manifest("50", "Böse", "../../x"), "steam", "steamapps", "appmanifest_50.acf");
        Write(""" "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" { "10" { "LastPlayed" "1700000000" "Playtime" "90" } } } } } } """, "steam", "userdata", "1", "config", "localconfig.vdf");
        var cover = Write("x", "steam", "appcache", "librarycache", "10", "abcdef", "library_600x900.jpg");

        var games = Libraries.Steam(At("steam")).OrderBy(game => game.Id).ToList();
        Assert.Equal(["steam:10", "steam:20"], games.Select(game => game.Id));
        Assert.Equal("steam://rungameid/10", games[0].Target);
        Assert.Equal(TimeSpan.FromMinutes(90), games[0].PlatformTime);
        Assert.Equal(new DateTime(2023, 11, 14, 22, 13, 20), games[0].PlatformLast);
        Assert.Equal(cover, games[0].Cover);
        Assert.Equal(Path.Combine(second, "steamapps", "common", "zwei"), games[1].Folder);
        Assert.Null(games[1].PlatformTime);
        Assert.Empty(Libraries.Steam(At("fehlt")));
    }

    [Fact]
    public void Epic_manifests_are_read()
    {
        Directory.CreateDirectory(At("spiel"));
        Write("x", "spiel", "bin", "a.exe");
        string Item(string app, string extra = "") => System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["DisplayName"] = "Epos", ["AppName"] = app, ["CatalogNamespace"] = "ns", ["CatalogItemId"] = "cat", ["InstallLocation"] = At("spiel"),
            ["LaunchExecutable"] = "bin/a.exe", ["MainGameAppName"] = extra, ["AppCategories"] = new[] { "public", "games" },
        });
        Write(Item("Fuchs"), "m", "1.item");
        Write(Item("Zusatz", "Fuchs"), "m", "2.item");
        Write(Item("a&b?x"), "m", "3.item");
        Write("{ kaputt", "m", "4.item");
        Write("[]", "m", "5.txt");
        var game = Assert.Single(Libraries.Epic(At("m")));
        Assert.Equal("com.epicgames.launcher://apps/ns%3Acat%3AFuchs?action=launch&silent=true", game.Target);
        Assert.Equal(At("spiel", "bin", "a.exe"), game.Icon);
    }

    [Fact]
    public void Xbox_games_start_through_their_app_entry()
    {
        const string config = """<Game configVersion="1"><Identity Name="Firma.Spiel" Publisher="CN=x"/><ShellVisuals DefaultDisplayName="Weltraum" Square480x480Logo="logo.png" StoreLogo="..\..\geheim.png"/></Game>""";
        Write(config, "d", "Eigene Spiele", "Weltraum", "Content", "MicrosoftGame.config");
        var logo = Write("x", "d", "Eigene Spiele", "Weltraum", "Content", "logo.png");
        Write(config.Replace("Firma.Spiel", "Firma.Ohne"), "d", "XboxGames", "Ohne", "Content", "MicrosoftGame.config");
        Write("""<!DOCTYPE a [<!ENTITY b "c">]><Game>&b;</Game>""", "d", "XboxGames", "Kaputt", "Content", "MicrosoftGame.config");
        File.WriteAllBytes(At("d", ".GamingRoot"), [.. "RGBX"u8, 1, 0, 0, 0, .. Encoding.Unicode.GetBytes("Eigene Spiele\0")]);
        var game = Assert.Single(Libraries.Xbox([At("d")], [new AppEntry("Firma.Spiel_abc!Game", "Weltraum")]));
        Assert.Equal((@"shell:AppsFolder\Firma.Spiel_abc!Game", "Weltraum", logo), (game.Target, game.Name, game.Cover));
        File.WriteAllBytes(At("d", ".GamingRoot"), [.. "RGBX"u8, 1, 0, 0, 0, .. Encoding.Unicode.GetBytes("..\\..\0")]);
        Assert.Empty(Libraries.Xbox([At("d")], []));
    }

    [Fact]
    public void Battle_net_games_come_from_the_uninstall_list()
    {
        var program = Write("x", "ow", "Overwatch Launcher.exe");
        var game = Assert.Single(Libraries.BattleNet(
        [
            new("Overwatch", "Blizzard Entertainment", "", At("ow"), $"\"{program}\",0"),
            new("Battle.net", "Blizzard Entertainment", "", At("ow"), program),
            new("Anderes", "Firma", "", At("ow"), program),
            new("Weg", "Blizzard Entertainment", "", At("weg"), program),
        ]));
        Assert.Equal((program, "Overwatch"), (game.Target, game.Name));
    }

    [Fact]
    public void Running_games_are_recognised_by_path()
    {
        var games = new[]
        {
            new Game("a", "A", GameSource.Steam, "", @"C:\Spiele\Welt"), new Game("b", "B", GameSource.Steam, "", @"C:\Spiele\Welt\Extra"),
            new Game("c", "C", GameSource.Own, @"D:\c.exe"), new Game("d", "D", GameSource.Steam, "", @"C:\"),
        };
        string? Find(string? preferred, params string[] programs) => GameList.Running(games, programs, preferred)?.Id;
        Assert.Equal("a", Find(null, @"C:\Windows\x.exe", @"c:\spiele\welt\bin\spiel.exe"));
        Assert.Equal("b", Find(null, @"C:\Spiele\Welt\Extra\b.exe"));
        Assert.Equal("c", Find(null, @"d:\C.exe"));
        Assert.Null(Find(null, @"C:\Spiele\Weltall\x.exe", @"C:\Spiele\Welt\UnityCrashHandler64.exe", @"D:\anders.exe"));
        Assert.Equal("c", Find("c", @"C:\Spiele\Welt\a.exe", @"D:\c.exe"));
    }

    [Fact]
    public void Sessions_count_only_real_playing_time()
    {
        var tracker = new GameTracker(TimeSpan.FromSeconds(10));
        var (game, other) = (new Game("a", "A", GameSource.Own, "a"), new Game("b", "B", GameSource.Own, "b"));
        var (played, sessions, started) = (TimeSpan.Zero, new List<(string, GameSession)>(), 0);
        tracker.Started += _ => started++;
        tracker.Played += (_, time) => played += time;
        tracker.Ended += (ended, session) => sessions.Add((ended.Id, session));
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        void Step(Game? running, double seconds = 10, double? cpu = null) => tracker.Update(running, cpu is null ? null : new GameSample(cpu, null, cpu), now = now.AddSeconds(seconds));
        Step(game);
        Step(game, cpu: 20);
        Step(null);
        Step(game, cpu: 40);
        Step(game, 7200);
        Step(game);
        Step(null);
        Assert.Empty(sessions);
        Step(null);
        Assert.Equal(TimeSpan.FromSeconds(40), played);
        var session = Assert.Single(sessions).Item2;
        Assert.Equal((40, 30d, null, 40d), (session.Seconds, session.Cpu, session.Gpu, session.Memory));
        Step(game);
        Step(other);
        Assert.Equal(("a", "b", 3), (sessions[1].Item1, tracker.Current?.Id, started));
        tracker.End();
        Assert.Equal(3, sessions.Count);
        Assert.Null(tracker.Current);
    }

    [Fact]
    public void Store_keeps_games_time_and_profiles()
    {
        var store = new GameStore(At("games.json"));
        var id = store.Add(" Mein Spiel ", @"C:\a.exe", "-x")!;
        Assert.Null(store.Add("Doppelt", @"c:\A.exe"));
        store.AddTime(id, TimeSpan.FromSeconds(90), DateTime.UtcNow);
        store.Set(id, store.Of(id) with { Favorite = true, Profile = new GameProfile(ModeChoice.On, Companion: @"C:\obs.exe") });
        store.Set("steam:1", new GameData { Hidden = true });
        store.Set("steam:1", new GameData());

        store = new GameStore(At("games.json"));
        var game = Assert.Single(store.Own);
        Assert.Equal(("Mein Spiel", "-x"), (game.Name, game.Arguments));
        Assert.Equal((90, true, ModeChoice.On), (store.Of(id).Seconds, store.Of(id).Favorite, store.Of(id).Profile!.Mode));
        store.Remove("steam:1");
        store.Remove(id);
        Assert.Empty(new GameStore(At("games.json")).Own);
        File.WriteAllText(At("games.json"), "kaputt");
        Assert.NotNull(new GameStore(At("games.json")));
    }

    [Fact]
    public void Favourites_and_recent_games_come_first()
    {
        var games = new[] { new Game("a", "Älter", GameSource.Steam, "") { PlatformLast = new(2020, 1, 1) }, new Game("b", "B", GameSource.Epic, ""), new Game("c", "C", GameSource.Steam, ""), new Game("d", "D", GameSource.Steam, "") };
        var data = new Dictionary<string, GameData> { ["b"] = new() { Favorite = true }, ["c"] = new() { Last = new(2026, 1, 1) }, ["d"] = new() { Hidden = true } };
        string Order(GameSource? source = null, bool favorites = false, bool hidden = false, string filter = "") =>
            string.Concat(GameList.Arrange(games, id => data.GetValueOrDefault(id) ?? new(), source, favorites, hidden, filter).Select(game => game.Id));
        Assert.Equal("bca", Order());
        Assert.Equal("ca", Order(GameSource.Steam));
        Assert.Equal("b", Order(favorites: true));
        Assert.Equal("d", Order(hidden: true));
        Assert.Equal("a", Order(filter: "ALT"));
    }

    [Fact]
    public void Gaming_mode_returns_to_the_old_plan_even_after_a_crash()
    {
        var store = new Plans { Active = new("Guid", Guid.NewGuid().ToString()) };
        var (old, fast) = (store.Active, Guid.NewGuid().ToString());
        var mode = new GamingMode(store, At("gaming.json"));
        mode.Enter(fast);
        Assert.Equal((true, fast), (mode.IsOn, store.Active!.Data));
        mode = new GamingMode(store, At("gaming.json"));
        Assert.Equal(old, store.Active);
        mode.Enter(fast);
        mode.Enter(null);
        Assert.Equal((true, old), (mode.IsOn, store.Active));
        mode.Enter(fast);
        var chosen = store.Active = new StoredValue("Guid", Guid.NewGuid().ToString());
        mode.Leave();
        Assert.Equal(chosen, store.Active);
        Assert.True(GamingMode.Wanted(false, ModeChoice.On) && GamingMode.Wanted(true, ModeChoice.Default));
        Assert.False(GamingMode.Wanted(true, ModeChoice.Off) || GamingMode.Wanted(false, ModeChoice.Default));
    }

    private sealed class Plans : IValueStore
    {
        public StoredValue? Active { get; set; }
        public StoredValue? Read(string key, string name) => Active;
        public void Write(string key, string name, StoredValue value) => Active = value;
        public void Delete(string key, string name) => throw new InvalidOperationException();
    }

    [Fact]
    public void Controller_presses_repeat_only_for_directions()
    {
        var pad = new PadInput();
        Assert.Empty(pad.Update(PadButtons.A, 0, 0, 0));
        Assert.Empty(pad.Update(PadButtons.None, 0, 0, 10));
        Assert.Equal([PadAction.Accept], pad.Update(PadButtons.A, 0, 0, 20));
        Assert.Empty(pad.Update(PadButtons.A, 0, 0, 900));
        Assert.Equal([PadAction.Right], pad.Update(PadButtons.None, 30000, 5000, 1000));
        Assert.Empty(pad.Update(PadButtons.None, 30000, 5000, 1300));
        Assert.Equal([PadAction.Right], pad.Update(PadButtons.None, 30000, 5000, 1430));
        Assert.Equal([PadAction.Up], pad.Update(PadButtons.None, 0, short.MaxValue, 1440));
        Assert.Equal([PadAction.Down], pad.Update(PadButtons.None, 0, short.MinValue, 1450));
        Assert.Empty(pad.Update(PadButtons.None, 3000, 3000, 1460));
        pad.Reset();
        Assert.Empty(pad.Update(PadButtons.B, 0, 0, 1470));
    }
}
