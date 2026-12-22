using System.Text.Json;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    private string FilePath => Path.Combine(_folder, "sub", "settings.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void First_start_uses_defaults()
    {
        using var store = new SettingsStore(FilePath);
        Assert.Equal(SettingsOrigin.Defaults, store.Origin);
        Assert.True(store.Current.FirstRun);
        Assert.Equal(NovaTheme.Dark, store.Current.Appearance.Theme);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Changes_survive_a_restart()
    {
        using (var store = new SettingsStore(FilePath))
        {
            store.Current.Appearance.Accent = "#22D3EE";
            store.Current.Dock.Edge = DockEdge.Left;
            store.Current.Dock.Pinned = [new("a!b", "Größe & Maß")];
            store.Current.Desktop.IconCells["C:\\x"] = new(3, 4);
            store.Current.Desktop.SetWallpaperFor(@"\\.\DISPLAY2", "nova-day");
            store.Current.Windows.OverviewKey = OverviewKey.CtrlAltUp;
            store.Current.Windows.Gap = 12;
            store.Current.Dock.OwnWindowsOnly = true;
            store.SaveSoon();
        }
        using var again = new SettingsStore(FilePath);
        Assert.Equal(SettingsOrigin.File, again.Origin);
        Assert.Equal("#22D3EE", again.Current.Appearance.Accent);
        Assert.Equal(DockEdge.Left, again.Current.Dock.Edge);
        Assert.Equal(new PinnedApp("a!b", "Größe & Maß"), Assert.Single(again.Current.Dock.Pinned));
        Assert.Equal(4, again.Current.Desktop.IconCells["C:\\x"].Row);
        Assert.Equal("nova-day", again.Current.Desktop.WallpaperFor(@"\\.\DISPLAY2"));
        Assert.Equal(OverviewKey.CtrlAltUp, again.Current.Windows.OverviewKey);
        Assert.Equal(12, again.Current.Windows.Gap);
        Assert.True(again.Current.Dock.OwnWindowsOnly);
    }

    [Fact]
    public async Task Changes_are_saved_after_a_short_delay()
    {
        using var store = new SettingsStore(FilePath, TimeSpan.FromMilliseconds(20));
        store.Current.Dock.Size = 64;
        for (var i = 0; i < 100 && !File.Exists(FilePath); i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Contains("\"size\": 64", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"version\": 1, \"dock\": { \"size\": ")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{ \"dock\": { \"edge\": \"nirgendwo\" } }")]
    [InlineData("{ \"dock\": { \"edge\": 77 } }")]
    public void Damaged_file_falls_back_to_the_backup(string damaged)
    {
        using (var store = new SettingsStore(FilePath))
        {
            store.Current.Dock.Size = 70;
            store.Flush();
            store.Current.Dock.Size = 72;
            store.Flush();
        }
        File.WriteAllText(FilePath, damaged);
        using var again = new SettingsStore(FilePath);
        Assert.Equal(SettingsOrigin.Backup, again.Origin);
        Assert.Equal(70, again.Current.Dock.Size);
        Assert.Equal(damaged, File.ReadAllText(FilePath + ".damaged"));
    }

    [Fact]
    public void Damaged_file_without_backup_uses_defaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "kaputt");
        using var store = new SettingsStore(FilePath);
        Assert.Equal(SettingsOrigin.Defaults, store.Origin);
    }

    [Fact]
    public void Invalid_values_are_corrected()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """
            { "version": 99, "unbekannt": true,
              "appearance": { "accent": "rot", "transparency": 900 },
              "desktop": { "wallpaper": " ", "iconCells": null, "wallpapers": null },
              "windows": { "gap": 500 },
              "dock": { "size": 5, "pinned": [ { "id": "a", "name": "A" }, { "id": "A", "name": "B" }, { "id": "", "name": "C" }, null ] },
              "launcher": null }
            """);
        using var store = new SettingsStore(FilePath);
        var settings = store.Current;
        Assert.Equal(NovaSettings.CurrentVersion, settings.Version);
        Assert.Equal(AppearanceSettings.DefaultAccent, settings.Appearance.Accent);
        Assert.Equal(100, settings.Appearance.Transparency);
        Assert.Equal(DesktopSettings.WallpaperAuto, settings.Desktop.Wallpaper);
        Assert.NotNull(settings.Desktop.IconCells);
        Assert.NotNull(settings.Desktop.Wallpapers);
        Assert.Equal(WindowSettings.MaxGap, settings.Windows.Gap);
        Assert.Equal(DockSettings.MinSize, settings.Dock.Size);
        Assert.Single(settings.Dock.Pinned);
        Assert.NotNull(settings.Launcher);
    }

    [Fact]
    public void Export_import_and_reset()
    {
        var export = Path.Combine(_folder, "export.json");
        using var store = new SettingsStore(FilePath);
        store.Current.Dock.Size = 66;
        store.Export(export);

        var changes = new List<(object?, string?)>();
        store.Changed += (section, property) => changes.Add((section, property));
        store.Reset();
        Assert.Equal(56, store.Current.Dock.Size);
        Assert.False(store.Current.FirstRun);
        store.Import(export);
        Assert.Equal(66, store.Current.Dock.Size);
        Assert.Equal([(null, null), (null, null)], changes);

        store.Current.Dock.Size = 60;
        Assert.Equal((store.Current.Dock, nameof(DockSettings.Size)), changes[^1]);
    }

    [Fact]
    public void Failed_import_keeps_the_current_settings()
    {
        var file = Path.Combine(_folder, "falsch.json");
        File.WriteAllText(file, "{");
        using var store = new SettingsStore(FilePath);
        store.Current.Dock.Size = 66;
        Assert.ThrowsAny<JsonException>(() => store.Import(file));
        Assert.Equal(66, store.Current.Dock.Size);
    }

    [Fact]
    public void Replaced_settings_are_no_longer_watched()
    {
        using var store = new SettingsStore(FilePath);
        var old = store.Current;
        store.Reset();
        var changed = false;
        store.Changed += (_, _) => changed = true;
        old.Dock.Size = 70;
        Assert.False(changed);
    }
}
