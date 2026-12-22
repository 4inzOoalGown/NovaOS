using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Restore;
using NovaOS.Core.Settings;
using NovaOS.Core.Updates;

namespace NovaOS.UnitTests;

public sealed class UpdateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;
    private readonly Batch _store = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private string At(string name) => Path.Combine(_root, name);

    // Schreibt gebündelt wie Windows mit Administratorrechten
    private sealed class Batch : IValueStore
    {
        public readonly Dictionary<(string, string), StoredValue> Values = [];
        public int Calls, FailAfter = int.MaxValue;

        public StoredValue? Read(string key, string name) => Values.GetValueOrDefault((key, name));
        public void Write(string key, string name, StoredValue value) => throw new NotSupportedException();
        public void Delete(string key, string name) => throw new NotSupportedException();

        public void Apply(IReadOnlyList<ValueChange> changes)
        {
            Calls++;
            var done = 0;
            foreach (var (key, name, value) in changes)
            {
                if (done++ >= FailAfter)
                    throw new OperationCanceledException();
                if (value is null)
                    Values.Remove((key, name));
                else
                    Values[(key, name)] = value;
            }
        }
    }

    private static readonly UpdateChoice Full = new()
    {
        QualityDays = 7, FeatureDays = 90, PausedSince = new DateOnly(2026, 12, 22), NoDrivers = true, Notify = true, Hours = new ActiveHours(8, 23),
    };

    [Fact]
    public void Choices_are_written_read_and_removed_completely()
    {
        var journal = new ChangeJournal(At("journal.json"));
        var changes = new WindowsChanges(_store, At("changes.json"), journal);
        changes.Set(UpdateRules.Difference(new UpdateChoice(), Full));
        Assert.Equal(1, _store.Calls);
        Assert.Equal(Full, UpdateRules.Read(changes.Read));
        Assert.Equal(11, changes.Entries.Count);
        Assert.Equal(new StoredValue("String", "2026-12-22"), _store.Values[(UpdateRules.Policies, "PauseQualityUpdatesStartTime")]);
        changes.Set(UpdateRules.Difference(Full, Full with { QualityDays = 0 }));
        Assert.Equal(StoredValue.Number(1), _store.Values[(UpdateRules.Policies, "DeferQualityUpdates")]);
        changes.Set(UpdateRules.Difference(UpdateRules.Read(changes.Read), new UpdateChoice()));
        Assert.Empty(_store.Values);
        Assert.Empty(changes.Entries);
        Assert.Equal(22, journal.Entries.Count);
        Assert.Equal(22, new ChangeJournal(At("journal.json")).Entries.Count);
    }

    [Fact]
    public void Foreign_rules_come_back_with_one_request()
    {
        _store.Values[(UpdateRules.Policies, "ExcludeWUDriversInQualityUpdate")] = StoredValue.Number(0);
        var changes = new WindowsChanges(_store, At("changes.json"));
        changes.Set(UpdateRules.Difference(UpdateRules.Read(changes.Read), Full));
        _store.Calls = 0;
        Assert.Equal((11, 0), new WindowsChanges(_store, At("changes.json")).RestoreAll());
        Assert.Equal(1, _store.Calls);
        Assert.Equal(StoredValue.Number(0), Assert.Single(_store.Values).Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Declined_rights_keep_the_log_true(int written)
    {
        var changes = new WindowsChanges(_store, At("changes.json"), new ChangeJournal(At("journal.json")));
        _store.FailAfter = written;
        Assert.Throws<OperationCanceledException>(() => changes.Set(UpdateRules.Difference(new UpdateChoice(), Full)));
        Assert.Equal(written, changes.Entries.Count);
        Assert.Equal(written, new WindowsChanges(_store, At("changes.json")).Entries.Count);
        _store.FailAfter = 0;
        if (written > 0)
            Assert.Throws<OperationCanceledException>(() => changes.RestoreAll());
        Assert.Equal(written, changes.Entries.Count);
        _store.FailAfter = int.MaxValue;
        changes.RestoreAll();
        Assert.Empty(_store.Values);
    }

    [Fact]
    public void Elevated_values_survive_the_command_line()
    {
        var changes = UpdateRules.Difference(new UpdateChoice(), Full);
        var text = UpdateRules.ToText(changes);
        Assert.DoesNotContain(' ', text);
        Assert.Equal(changes, UpdateRules.FromText(StartOptions.Parse([$"{StartOptions.PoliciesName}={text}"]).Values));
        Assert.Null(Assert.Single(UpdateRules.FromText("AUOptions=-")!).Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NoAutoUpdate=1")]
    [InlineData("AUOptions=1")]
    [InlineData("AUOptions=2=3")]
    [InlineData("DeferQualityUpdatesPeriodInDays=36")]
    [InlineData("DeferQualityUpdatesPeriodInDays=-1")]
    [InlineData("ActiveHoursStart=24")]
    [InlineData("PauseQualityUpdatesStartTime=morgen")]
    [InlineData("AUOptions=2;WUServer=x")]
    [InlineData(@"..\Run=1")]
    public void Elevated_writes_accept_only_known_rules(string? text) => Assert.Null(UpdateRules.FromText(text));

    [Fact]
    public void Pauses_end_and_hours_are_limited()
    {
        Assert.Equal(new DateOnly(2027, 1, 26), UpdateRules.PausedUntil(Full, new DateOnly(2026, 12, 22)));
        Assert.Null(UpdateRules.PausedUntil(Full, new DateOnly(2027, 1, 26)));
        Assert.True(UpdateRules.IsValid(new ActiveHours(20, 6)));
        Assert.True(UpdateRules.IsValid(new ActiveHours(6, 0)));
        Assert.False(UpdateRules.IsValid(new ActiveHours(5, 0)));
        Assert.False(UpdateRules.IsValid(new ActiveHours(8, 8)));
        Assert.False(UpdateRules.IsValid(new ActiveHours(-1, 8)));
    }

    [Fact]
    public void Updates_are_classified()
    {
        Assert.Equal(UpdateKind.Security, UpdateKinds.Of(false, ["0FA1201D-4330-4FA8-8AE9-B877473B6441"], null));
        Assert.Equal(UpdateKind.Security, UpdateKinds.Of(false, [], "Critical"));
        Assert.Equal(UpdateKind.Driver, UpdateKinds.Of(true, ["0fa1201d-4330-4fa8-8ae9-b877473b6441"], null));
        Assert.Equal(UpdateKind.Definition, UpdateKinds.Of(false, ["e0789628-ce08-4437-be74-2495b842f43b"], ""));
        Assert.Equal(UpdateKind.Other, UpdateKinds.Of(false, [], null));
        Assert.Equal("update.error.offline", UpdateKinds.Reason(unchecked((int)0x80072EE7)));
        Assert.Equal("update.error.other", UpdateKinds.Reason(-1));
    }

    [Fact]
    public void Newest_release_is_found()
    {
        const string Page = "https://github.com/4inzOoalGown/NovaOS/releases/tag/";
        string Item(string tag, bool draft = false, string page = Page) => $$"""{"tag_name":"{{tag}}","html_url":"{{page}}{{tag}}","draft":{{(draft ? "true" : "false")}},"published_at":"2026-12-22T10:00:00Z"}""";
        var json = $"[{Item("v0.7.0-alpha")},{Item("v0.10.0-alpha")},{Item("v0.9.0")},{Item("v2.0.0", draft: true)},{Item("v3.0.0", page: "https://evil.example/")},{Item("novaos-core-0.3.0")}]";
        Assert.Equal("0.10.0-alpha", NovaReleases.Newest(json)!.Version);
        Assert.Null(NovaReleases.Newest("[]"));
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => NovaReleases.Newest("{}"));
        Assert.True(NovaReleases.IsNewer("0.7.0", "0.7.0-alpha"));
        Assert.True(NovaReleases.IsNewer("0.7.0-beta", "0.7.0-alpha"));
        Assert.False(NovaReleases.IsNewer("0.7.0-alpha", "0.7.0-alpha"));
        Assert.False(NovaReleases.IsNewer("kaputt", "0.7.0"));
    }

    [Fact]
    public void Restart_plan_waits_for_games_and_drops_missed_times()
    {
        var now = new DateTime(2026, 12, 22, 22, 0, 0);
        Assert.Equal(new DateTime(2026, 12, 23, 3, 0, 0), RestartPlan.Next(new TimeOnly(3, 0), now));
        Assert.Equal(new DateTime(2026, 12, 22, 23, 0, 0), RestartPlan.Next(new TimeOnly(23, 0), now));
        var plan = new RestartPlan();
        plan.Set(now);
        Assert.False(plan.IsDue(now.AddMinutes(-1), false));
        Assert.False(plan.IsDue(now, true));
        Assert.Equal(now + RestartPlan.Delay, plan.Time);
        Assert.True(plan.IsDue(now + RestartPlan.Delay, false));
        Assert.Null(plan.Time);
        plan.Set(now);
        Assert.False(plan.IsDue(now.AddHours(5), false));
        Assert.Null(plan.Time);
    }

    [Fact]
    public void Snapshots_are_daily_limited_and_restorable()
    {
        var snapshots = new SnapshotStore(At("backups"));
        var settings = new NovaSettings();
        var day = new DateTime(2026, 12, 1, 8, 0, 0);
        Assert.True(snapshots.Save(settings, SnapshotReason.Daily, day));
        Assert.False(snapshots.Save(settings, SnapshotReason.Manual, day.AddHours(1)));
        for (var index = 1; index <= 20; index++)
        {
            settings.Dock.Size = 30 + index;
            Assert.True(snapshots.Save(settings, SnapshotReason.Daily, day.AddDays(index)));
        }
        settings.Dock.Size = 60;
        Assert.False(snapshots.Save(settings, SnapshotReason.Daily, day.AddDays(20).AddHours(1)));
        File.WriteAllText(At("backups/fremd.json"), "{}");
        Assert.Equal(SnapshotStore.Limit, snapshots.List().Count);

        using var store = new SettingsStore(At("settings.json"), snapshots: snapshots);
        store.Current.Dock.Size = 44;
        store.Restore(snapshots.List()[1]);
        Assert.Equal(49, store.Current.Dock.Size);
        Assert.Equal((SnapshotReason.Restore, 44), (snapshots.List()[0].Reason, SnapshotStore.Read(snapshots.List()[0]).Dock.Size));
        File.WriteAllText(snapshots.List()[1].Path, "kaputt");
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => store.Restore(snapshots.List()[1]));
        Assert.Equal(49, store.Current.Dock.Size);
    }

    [Fact]
    public void Removal_deletes_only_own_files()
    {
        var paths = new NovaPaths(At("daten"));
        using (var store = new SettingsStore(paths.Settings, snapshots: new SnapshotStore(paths.Snapshots)))
        {
            store.Current.Dock.Size = 40;
            store.Reset();
        }
        new ChangeJournal(paths.Journal).Add("k", "a", null, StoredValue.Number(1));
        Directory.CreateDirectory(paths.Designs);
        File.WriteAllText(Path.Combine(paths.Designs, "Mein.json"), "{}");
        File.WriteAllText(Path.Combine(paths.Root, "Urlaub.txt"), "x");
        Assert.False(OwnFiles.Delete(paths));
        Assert.Equal([Path.Combine(paths.Root, "Urlaub.txt")], Directory.EnumerateFileSystemEntries(paths.Root));
        File.Delete(Path.Combine(paths.Root, "Urlaub.txt"));
        Assert.True(OwnFiles.Delete(paths));
        Assert.True(OwnFiles.Delete(paths));
    }

    [Fact]
    public void Removal_covers_every_file()
    {
        var paths = new NovaPaths(At("alles"));
        var files = typeof(NovaPaths).GetProperties().Where(property => property.PropertyType == typeof(string)).Select(property => (string)property.GetValue(paths)!)
            .Where(path => Path.HasExtension(path)).ToList();
        Assert.True(files.Count >= 11);
        foreach (var file in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "x");
        }
        Assert.True(OwnFiles.Delete(paths));
        Assert.False(Directory.Exists(paths.Root));
    }

    [Fact]
    public void Crashes_restart_at_most_into_safe_mode()
    {
        var runs = new List<(bool Safe, bool Restart)>();
        for (var index = 0; index < 3; index++)
        {
            var guard = new SessionGuard(At("session.json"));
            guard.Begin();
            runs.Add((guard.SafeModeAdvised, guard.MayRestart));
        }
        Assert.Equal([(false, true), (false, true), (true, false)], runs);
    }

    [Fact]
    public void New_start_options_are_understood()
    {
        Assert.Equal(StartCommand.Undo, StartOptions.Parse(["--undo"]).Command);
        Assert.Equal(StartCommand.RestorePoint, StartOptions.Parse(["--restore-point"]).Command);
        var options = StartOptions.Parse(["--after=42", "--safe"]);
        Assert.Equal((42, true), (options.After, options.SafeMode));
        Assert.Equal(0, StartOptions.Parse(["--after=x"]).After);
        Assert.Null(StartOptions.Parse([]).After);
    }
}
