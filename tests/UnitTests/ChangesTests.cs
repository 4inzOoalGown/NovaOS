using NovaOS.Core.Changes;
using NovaOS.Core.Cleaning;
using NovaOS.Core.Localization;
using NovaOS.Core.Monitoring;

namespace NovaOS.UnitTests;

public sealed class ChangesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;
    private readonly Store _store = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed class Store : IValueStore
    {
        public readonly Dictionary<(string, string), StoredValue> Values = [];
        public Action? BeforeWrite;

        public StoredValue? Read(string key, string name) => Values.GetValueOrDefault((key, name));

        public void Write(string key, string name, StoredValue value)
        {
            BeforeWrite?.Invoke();
            Values[(key, name)] = value;
        }

        public void Delete(string key, string name)
        {
            BeforeWrite?.Invoke();
            Values.Remove((key, name));
        }
    }

    private static StoredValue N(long value) => StoredValue.Number(value);

    private string At(params string[] parts) => Path.Combine([_root, .. parts]);

    private WindowsChanges Open() => new(_store, At("changes.json"));

    private string Write(string content, int hoursOld, params string[] parts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(At(parts))!);
        File.WriteAllText(At(parts), content);
        File.SetLastWriteTimeUtc(At(parts), DateTime.UtcNow.AddHours(-hoursOld));
        if (OperatingSystem.IsWindows())
            File.SetCreationTimeUtc(At(parts), DateTime.UtcNow.AddHours(-hoursOld));
        return At(parts);
    }

    [Fact]
    public void Original_values_survive_a_restart_and_come_back()
    {
        _store.Values[("k", "a")] = N(7);
        var changes = Open();
        changes.Set("k", "a", N(0));
        changes.Set("k", "a", N(1));
        changes.Set("k", "neu", N(1));
        changes.Set("k", "neu", N(1));

        changes = Open();
        Assert.Equal(2, changes.Entries.Count);
        Assert.Equal((2, 0), changes.RestoreAll());
        Assert.Equal(N(7), _store.Read("k", "a"));
        Assert.Null(_store.Read("k", "neu"));
        Assert.Empty(Open().Entries);
    }

    [Fact]
    public void Original_is_saved_before_anything_changes()
    {
        _store.Values[("k", "a")] = N(7);
        var saved = false;
        _store.BeforeWrite = () => saved = File.ReadAllText(At("changes.json")).Contains("\"data\": \"7\"");
        Open().Set("k", "a", N(0));
        Assert.True(saved);

        Directory.CreateDirectory(At("gesperrt.json"));
        Assert.ThrowsAny<Exception>(() => new WindowsChanges(_store, At("gesperrt.json")).Set("k", "a", N(5)));
        Assert.Equal(N(0), _store.Read("k", "a"));
    }

    [Fact]
    public void Later_changes_by_others_are_respected()
    {
        _store.Values[("k", "a")] = N(7);
        var changes = Open();
        changes.Set("k", "a", N(0));
        _store.Values[("k", "a")] = N(3);
        Assert.Equal((0, 1), changes.RestoreAll());
        Assert.Equal(N(3), _store.Read("k", "a"));

        changes.Set("k", "a", N(0));
        _store.Values[("k", "a")] = N(4);
        changes.Set("k", "a", N(0));
        Assert.True(changes.Restore("k", "a"));
        Assert.Equal(N(4), _store.Read("k", "a"));
    }

    [Fact]
    public void Going_back_by_hand_leaves_no_entry()
    {
        _store.Values[("k", "a")] = N(7);
        var changes = Open();
        changes.Set("k", "a", N(0));
        changes.Set("k", "a", N(7));
        Assert.Empty(changes.Entries);
    }

    [Fact]
    public void Every_privacy_item_can_be_switched_both_ways()
    {
        foreach (var item in Privacy.Items)
        {
            _store.Values.Clear();
            var changes = Open();
            Assert.Equal(item.PrivateWhenMissing, Privacy.IsPrivate(changes, item));
            Privacy.Set(changes, item, true);
            Assert.True(Privacy.IsPrivate(changes, item));
            Privacy.Set(changes, item, false);
            Assert.DoesNotContain(changes.Entries, entry => entry.Original == entry.Current);
            if (!item.PrivateWhenMissing)
                Assert.Empty(_store.Values);

            foreach (var value in item.Values)
                _store.Values[(value.Key, value.Name)] = N(value.Private);
            Privacy.Set(changes, item, false);
            Assert.False(Privacy.IsPrivate(changes, item) && !item.PrivateWhenMissing);
            changes.RestoreAll();
            Assert.True(Privacy.IsPrivate(changes, item));
            foreach (var key in new[] { $"privacy.{item.Id}", $"privacy.{item.Id}.info" })
                Assert.True(Texts.All("de").ContainsKey(key) && Texts.All("en").ContainsKey(key), key);
        }
    }

    [Fact]
    public void Startup_entries_are_parked_and_brought_back()
    {
        var command = new StoredValue("ExpandString", "%APPDATA%\\a.exe -x");
        _store.Values[(StartupSwitch.RunKey, "A")] = command;
        var link = Write("x", 0, "Autostart", "B.lnk");
        StartupSwitch Load() => new(_store, At("startup.json"), At("Autostart"), At("geparkt"));
        var startup = Load();
        Assert.True(startup.Disable(new("A", command.Data, StartupSource.UserRegistry)));
        Assert.True(startup.Disable(new("B", $"\"{link}\"", StartupSource.UserFolder)));
        Assert.False(startup.Disable(new("A", command.Data, StartupSource.UserRegistry)));
        Assert.False(startup.Disable(new("M", "m.exe", StartupSource.MachineRegistry)));
        Assert.Empty(_store.Values);
        Assert.False(File.Exists(link));

        startup = Load();
        Assert.Equal(2, startup.Parked.Count);
        _store.Values[(StartupSwitch.RunKey, "A")] = N(1);
        Assert.Equal((1, 1), startup.EnableAll());
        Assert.True(File.Exists(link));
        _store.Values.Clear();
        Assert.True(startup.Enable(startup.Parked[0]));
        Assert.Equal(command, _store.Read(StartupSwitch.RunKey, "A"));
        Assert.Empty(Load().Parked);
    }

    [Fact]
    public void Nova_starts_with_windows_only_on_request()
    {
        var startup = new StartupSwitch(_store, At("startup.json"), At("a"), At("b"));
        const string program = @"C:\Meine Programme\NovaOS.exe";
        Assert.False(startup.StartsNova(program));
        startup.SetNova(program, true);
        Assert.True(startup.StartsNova(program));
        Assert.False(startup.StartsNova(@"C:\anders\NovaOS.exe"));
        startup.SetNova(program, false);
        Assert.Empty(_store.Values);
    }

    [Fact]
    public void Only_old_files_inside_the_area_are_deleted()
    {
        var old = Write("12345", 50, "a", "b", "temp", "alt.tmp");
        var deep = Write("123", 50, "a", "b", "temp", "ordner", "tief.tmp");
        var fresh = Write("neu", 1, "a", "b", "temp", "neu.tmp");
        var outside = Write("wichtig", 50, "a", "b", "wichtig.txt");
        Directory.SetLastWriteTimeUtc(At("a", "b", "temp", "ordner"), DateTime.UtcNow.AddHours(-50));
        if (!OperatingSystem.IsWindows())
            Directory.CreateSymbolicLink(At("a", "b", "temp", "link"), At("a", "b"));
        var area = new CleanArea("temp", [At("a", "b", "temp")], TimeSpan.FromHours(24), true);
        var scan = Cleaner.Scan(area, [], DateTime.UtcNow, CancellationToken.None);
        Assert.Equal([old, deep], scan.Files.Select(file => file.Path).Order());
        Assert.Equal(8, scan.Size);

        File.SetLastWriteTimeUtc(deep, DateTime.UtcNow);
        var forged = scan with { Files = [.. scan.Files, new CleanFile(outside, 7), new CleanFile(At("a", "b", "temp", "link", "wichtig.txt"), 7), new CleanFile(At("a", "b", "temp", "..", "wichtig.txt"), 7)] };
        var result = Cleaner.Delete(forged, [], null, CancellationToken.None);
        Assert.Equal(new CleanResult(1, 5, 4), result);
        Assert.True(File.Exists(outside) && File.Exists(fresh) && File.Exists(deep));
        Assert.False(File.Exists(old));
    }

    [Fact]
    public void Dangerous_folders_are_never_cleaned()
    {
        var personal = new[] { At("nutzer", "ich", "Dokumente") };
        Assert.False(Cleaner.IsSafe("/", personal));
        Assert.False(Cleaner.IsSafe("temp", personal));
        Assert.False(Cleaner.IsSafe("/a/b", personal));
        Assert.False(Cleaner.IsSafe(At("nutzer", "ich"), personal));
        Assert.False(Cleaner.IsSafe(At("nutzer", "ich", "Dokumente") + "/", personal));
        Assert.True(Cleaner.IsSafe(At("nutzer", "ich", "Temp"), personal));
        Write("x", 90, "nutzer", "ich", "alt.txt");
        Assert.Empty(Cleaner.Scan(new CleanArea("x", [At("nutzer", "ich")], default, true), personal, DateTime.UtcNow, CancellationToken.None).Files);
    }

    [Fact]
    public void Largest_files_come_first()
    {
        Write("1", 0, "g", "a");
        Write("12345", 0, "g", "b", "c");
        Write("123", 0, "g", "d");
        Assert.Equal([5L, 3L], Cleaner.Largest([At("g"), At("g", "b")], 5, 2, CancellationToken.None).Select(file => file.Size));
    }
}
