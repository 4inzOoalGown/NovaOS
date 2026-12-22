using System.IO.Compression;
using NovaOS.Core.Appearance;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class DesignTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8];
    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string At(params string[] parts) => Path.Combine([_folder, .. parts]);

    private string Picture(string name = "Mein Bild.PNG")
    {
        File.WriteAllBytes(At(name), Png);
        return At(name);
    }

    private string Package(Action<ZipArchive> fill)
    {
        var path = At(Guid.NewGuid().ToString("N") + DesignFile.Extension);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        fill(zip);
        return path;
    }

    private static void Add(ZipArchive zip, string name, byte[] content)
    {
        using var stream = zip.CreateEntry(name).Open();
        stream.Write(content);
    }

    private static void Add(ZipArchive zip, string name, string content) => Add(zip, name, System.Text.Encoding.UTF8.GetBytes(content));

    [Fact]
    public void Built_in_designs_are_valid_and_distinct()
    {
        Assert.Equal(6, Design.BuiltIn.Count);
        Assert.All(Design.BuiltIn, design =>
        {
            Assert.Equal(design, design.Normalized());
            Assert.False(design.HasOwnPicture);
            Assert.True(NovaColor.TryParse(design.Accent, out _));
        });
        Assert.Equal(6, Design.BuiltIn.Select(design => design.Name).Distinct().Count());
        Assert.Equal(6, Design.BuiltIn.Select(design => (design.Theme, design.Accent, design.Wallpaper)).Distinct().Count());
    }

    [Fact]
    public void Design_is_applied_and_recognised()
    {
        var settings = new NovaSettings();
        var dusk = Design.BuiltIn.Single(design => design.Name == "dusk");
        Assert.False(dusk.Matches(settings));
        dusk.ApplyTo(settings);
        Assert.True(dusk.Matches(settings));
        Assert.Equal(("dusk", "#F43F5E", 35, NovaTheme.Dark), (settings.Desktop.Wallpaper, settings.Appearance.Accent, settings.Appearance.Transparency, settings.Appearance.Theme));
        Assert.Equal(dusk with { Name = "Meins" }, Design.From(settings, "Meins"));
        settings.Appearance.Accent = "#f43f5e";
        Assert.True(dusk.Matches(settings));
        settings.Appearance.Transparency = 36;
        Assert.False(dusk.Matches(settings));
    }

    [Fact]
    public void Invalid_values_are_corrected()
    {
        var design = new Design("  Sehr \t lang " + new string('x', 80), (NovaTheme)77, "rot", 400, " ").Normalized();
        Assert.Equal(Design.MaxName, design.Name.Length);
        Assert.StartsWith("Sehr lang", design.Name);
        Assert.Equal((NovaTheme.Dark, AppearanceSettings.DefaultAccent, 100, DesktopSettings.WallpaperAuto), (design.Theme, design.Accent, design.Transparency, design.Wallpaper));
        Assert.Equal("Design", new Design(" ", NovaTheme.Light, "#000000", 0, "plain").Normalized().Name);
    }

    [Fact]
    public void Package_carries_the_design_and_its_picture()
    {
        var path = At("export", "Urlaub" + DesignFile.Extension);
        DesignFile.Save(path, new Design("Urlaub", NovaTheme.Light, "#10b981", 20, Picture()));
        using (var zip = ZipFile.OpenRead(path))
            Assert.Equal(["design.json", "wallpaper.png"], zip.Entries.Select(entry => entry.FullName));

        var loaded = DesignFile.Load(path, At("bilder"));
        Assert.Equal(("Urlaub", NovaTheme.Light, "#10B981", 20), (loaded.Name, loaded.Theme, loaded.Accent, loaded.Transparency));
        Assert.Equal(At("bilder"), Path.GetDirectoryName(loaded.Wallpaper));
        Assert.Equal(Png, File.ReadAllBytes(loaded.Wallpaper));
        Assert.Equal(loaded.Wallpaper, DesignFile.Load(path, At("bilder")).Wallpaper);
        Assert.Single(Directory.GetFiles(At("bilder")));
    }

    [Fact]
    public void Package_without_own_picture_stays_small()
    {
        var path = At("Aurora" + DesignFile.Extension);
        DesignFile.Save(path, Design.BuiltIn[2]);
        Assert.Equal(Design.BuiltIn[2], DesignFile.Load(path, At("bilder")));
        Assert.False(Directory.Exists(At("bilder")));

        DesignFile.Save(path, new Design("Weg", NovaTheme.Dark, "#8B5CF6", 30, At("gibt es nicht.png")));
        Assert.Equal(DesktopSettings.WallpaperAuto, DesignFile.Load(path, At("bilder")).Wallpaper);
    }

    [Theory]
    [InlineData("../../boese.png")]
    [InlineData("..\\boese.png")]
    [InlineData("C:\\Windows\\boese.png")]
    [InlineData("/etc/boese.png")]
    [InlineData("ordner/wallpaper.png")]
    [InlineData("wallpaper.exe")]
    [InlineData("wallpaper.png.exe")]
    [InlineData("anders.png")]
    public void Packages_cannot_write_outside_the_picture_folder(string name)
    {
        var path = Package(zip =>
        {
            Add(zip, "design.json", $$"""{ "name": "Falle", "theme": "dark", "accent": "#8B5CF6", "transparency": 30, "wallpaper": {{System.Text.Json.JsonSerializer.Serialize(name)}} }""");
            Add(zip, name, Png);
            Add(zip, "wallpaper.png", Png);
        });
        Assert.Throws<InvalidDataException>(() => DesignFile.Load(path, At("bilder")));
        Assert.False(Directory.Exists(At("bilder")));
        Assert.Empty(Directory.GetFiles(_folder, "boese*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Broken_packages_are_refused()
    {
        var valid = """{ "name": "Gut", "theme": "dark", "accent": "#8B5CF6", "transparency": 30, "wallpaper": "wallpaper.png" }""";
        string[] broken =
        [
            Package(zip => Add(zip, "anderes.txt", "x")),
            Package(zip => Add(zip, "design.json", "kein json")),
            Package(zip => Add(zip, "design.json", "null")),
            Package(zip => Add(zip, "design.json", """{ "name": "X", "theme": "bunt" }""")),
            Package(zip => Add(zip, "design.json", valid)),
            Package(zip => { Add(zip, "design.json", valid); Add(zip, "wallpaper.png", "MZ kein Bild"); }),
            Package(zip => Add(zip, "design.json", new string(' ', 70000) + valid)),
        ];
        Assert.All(broken, path => Assert.Throws<InvalidDataException>(() => DesignFile.Load(path, At("bilder"))));
        File.WriteAllText(At("kein-zip" + DesignFile.Extension), "kein zip");
        Assert.Throws<InvalidDataException>(() => DesignFile.Load(At("kein-zip" + DesignFile.Extension), At("bilder")));
        Assert.False(Directory.Exists(At("bilder")));
    }

    [Fact]
    public void Oversized_pictures_are_refused_while_unpacking()
    {
        var path = Package(zip =>
        {
            Add(zip, "design.json", """{ "name": "Gross", "theme": "dark", "accent": "#8B5CF6", "transparency": 30, "wallpaper": "wallpaper.png" }""");
            Add(zip, "wallpaper.png", [.. Png, .. new byte[5000]]);
        });
        Assert.Throws<InvalidDataException>(() => DesignFile.Load(path, At("bilder"), maxPicture: 1000));
        Assert.NotNull(DesignFile.Load(path, At("bilder"), maxPicture: 10000));
    }

    [Fact]
    public void Own_designs_are_saved_listed_and_deleted()
    {
        var store = new DesignStore(At("designs"));
        Assert.Empty(store.List());

        var saved = store.Save(new Design("Urlaub: Meer?", NovaTheme.Light, "#10B981", 20, Picture()));
        store.Save(Design.BuiltIn[3] with { Name = "abend" });
        store.Save(Design.BuiltIn[4] with { Name = "Abend" });
        Assert.Equal(["Abend", "Urlaub: Meer?"], store.List().Select(design => design.Name));
        Assert.Equal("graphite", store.List()[0].Wallpaper);
        Assert.StartsWith(At("designs", "images"), saved.Wallpaper);
        Assert.Equal(saved, store.List()[1]);
        Assert.Equal(saved, store.Save(saved));
        Assert.Single(Directory.GetFiles(At("designs", "images")));

        File.WriteAllText(At("designs", "kaputt.json"), "{");
        Assert.Equal(2, store.List().Count);

        store.Delete("urlaub: meer?", inUse: [saved.Wallpaper]);
        Assert.Single(store.List());
        Assert.True(File.Exists(saved.Wallpaper));
        store.Delete("Abend", inUse: []);
        Assert.Empty(store.List());
        Assert.False(File.Exists(saved.Wallpaper));
        store.Delete("gibt es nicht", inUse: []);
    }

    [Fact]
    public void Designs_travel_between_computers()
    {
        var first = new DesignStore(At("eins"));
        var second = new DesignStore(At("zwei"));
        var saved = first.Save(new Design("Urlaub", NovaTheme.Light, "#10B981", 20, Picture()));
        first.Export(saved, At("Urlaub" + DesignFile.Extension));

        var imported = second.Import(At("Urlaub" + DesignFile.Extension));
        Assert.Equal(saved with { Wallpaper = imported.Wallpaper }, imported);
        Assert.StartsWith(At("zwei", "images"), imported.Wallpaper);
        Assert.Equal(Png, File.ReadAllBytes(imported.Wallpaper));
        Assert.Equal(imported, Assert.Single(second.List()));
        Assert.Throws<InvalidDataException>(() => second.Import(Picture("kein-paket.png")));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, true)]
    [InlineData(new byte[] { 0x42, 0x4D, 0, 0 }, true)]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38 }, true)]
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0 }, false)]
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, false)]
    [InlineData(new byte[0], false)]
    public void Only_real_picture_formats_pass(byte[] start, bool expected) => Assert.Equal(expected, DesignFile.LooksLikePicture(start));
}
