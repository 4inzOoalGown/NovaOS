using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Appearance;

// Zusammenstellung aus Modus, Akzentfarbe, Transparenz und Hintergrund
public sealed record Design(string Name, NovaTheme Theme, string Accent, int Transparency, string Wallpaper)
{
    public const int MaxName = 40;

    // Der Name ist hier der Schlüssel des Anzeigetexts
    public static readonly IReadOnlyList<Design> BuiltIn =
    [
        new("night", NovaTheme.Dark, "#8B5CF6", 30, DesktopSettings.WallpaperNight),
        new("day", NovaTheme.Light, "#7C3AED", 30, DesktopSettings.WallpaperDay),
        new("aurora", NovaTheme.Dark, "#10B981", 40, "aurora"),
        new("dusk", NovaTheme.Dark, "#F43F5E", 35, "dusk"),
        new("graphite", NovaTheme.Dark, "#3B82F6", 15, "graphite"),
        new("paper", NovaTheme.Light, "#6366F1", 0, DesktopSettings.WallpaperPlain),
    ];

    public bool HasOwnPicture => !DesktopSettings.IsBuiltIn(Wallpaper);

    public static Design From(NovaSettings settings, string name) =>
        new(name, settings.Appearance.Theme, settings.Appearance.Accent, settings.Appearance.Transparency, settings.Desktop.Wallpaper);

    public void ApplyTo(NovaSettings settings)
    {
        settings.Appearance.Theme = Theme;
        settings.Appearance.Accent = Accent;
        settings.Appearance.Transparency = Transparency;
        settings.Desktop.Wallpaper = Wallpaper;
    }

    public bool Matches(NovaSettings settings) =>
        settings.Appearance.Theme == Theme && settings.Appearance.Transparency == Transparency
        && settings.Appearance.Accent.Equals(Accent, StringComparison.OrdinalIgnoreCase)
        && settings.Desktop.Wallpaper.Equals(Wallpaper, StringComparison.OrdinalIgnoreCase);

    // Ungültige Werte korrigieren
    public Design Normalized() => this with
    {
        Name = CleanName(Name) ?? "Design",
        Theme = Enum.IsDefined(Theme) ? Theme : NovaTheme.Dark,
        Accent = NovaColor.TryParse(Accent, out var color) ? color.ToString() : AppearanceSettings.DefaultAccent,
        Transparency = Math.Clamp(Transparency, 0, 100),
        Wallpaper = string.IsNullOrWhiteSpace(Wallpaper) ? DesktopSettings.WallpaperAuto : Wallpaper,
    };

    public static string? CleanName(string? name)
    {
        var clean = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length == 0 ? null : clean.Length > MaxName ? clean[..MaxName].TrimEnd() : clean;
    }
}

// Design als Paket zum Weitergeben: design.json und bei Bedarf das eigene Bild
public static class DesignFile
{
    public const string Extension = ".novadesign";
    public const long MaxPicture = 40L << 20;
    private const int MaxManifest = 64 << 10;
    private const string Manifest = "design.json", Picture = "wallpaper";
    private static readonly string[] PictureTypes = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"];

    public static bool IsPicture(string path) => PictureTypes.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static void Save(string path, Design design)
    {
        var picture = design.HasOwnPicture && IsPicture(design.Wallpaper) && File.Exists(design.Wallpaper) && new FileInfo(design.Wallpaper).Length <= MaxPicture
            ? design.Wallpaper : null;
        var stored = design.Normalized() with
        {
            Wallpaper = picture is not null ? Picture + Path.GetExtension(picture).ToLowerInvariant()
                : design.HasOwnPicture ? DesktopSettings.WallpaperAuto : design.Wallpaper,
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry(Manifest).Open(), new UTF8Encoding(false)))
                writer.Write(JsonFile.ToText(stored));
            if (picture is not null)
                zip.CreateEntryFromFile(picture, stored.Wallpaper, CompressionLevel.NoCompression);
        }
        File.Move(temporary, path, overwrite: true);
    }

    // Liest ein Paket. Ein eigenes Bild landet unter seinem Prüfwert im Bildordner.
    // Wirft InvalidDataException, wenn das Paket nicht den Erwartungen entspricht.
    public static Design Load(string path, string pictureFolder, long maxPicture = MaxPicture)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var manifest = zip.GetEntry(Manifest) ?? throw new InvalidDataException("design.json fehlt");
            var text = Encoding.UTF8.GetString(Read(manifest, MaxManifest));
            var design = (JsonFile.FromText<Design>(text) ?? throw new InvalidDataException("design.json ist leer")).Normalized();
            if (!design.HasOwnPicture)
                return design;

            // Nur der feste Name, nie ein Pfad aus dem Paket
            var extension = Path.GetExtension(design.Wallpaper).ToLowerInvariant();
            if (design.Wallpaper != Picture + extension || !PictureTypes.Contains(extension))
                throw new InvalidDataException("Unerwarteter Bildname");
            var bytes = Read(zip.GetEntry(design.Wallpaper) ?? throw new InvalidDataException("Bild fehlt"), maxPicture);
            if (!LooksLikePicture(bytes))
                throw new InvalidDataException("Kein Bild");
            return design with { Wallpaper = Store(bytes, extension, pictureFolder) };
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or ArgumentException)
        {
            throw new InvalidDataException("Ungültiges Design", error);
        }
    }

    // Bild unter seinem Prüfwert ablegen, gleiche Bilder nur einmal
    public static string Store(byte[] bytes, string extension, string pictureFolder)
    {
        Directory.CreateDirectory(pictureFolder);
        var target = Path.Combine(pictureFolder, Convert.ToHexString(SHA256.HashData(bytes))[..20].ToLowerInvariant() + extension);
        if (!File.Exists(target))
            File.WriteAllBytes(target, bytes);
        return target;
    }

    public static bool LooksLikePicture(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith<byte>([0xFF, 0xD8, 0xFF]) || bytes.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
        || bytes.StartsWith("BM"u8) || bytes.StartsWith("GIF8"u8) || bytes.StartsWith<byte>([0x49, 0x49, 0x2A, 0x00]) || bytes.StartsWith<byte>([0x4D, 0x4D, 0x00, 0x2A]);

    // Die Größenangabe im Paket kann falsch sein, deshalb zählt nur, was wirklich entpackt wird
    private static byte[] Read(ZipArchiveEntry entry, long limit)
    {
        if (entry.Length > limit)
            throw new InvalidDataException("Zu groß");
        using var source = entry.Open();
        using var target = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (target.Length + read > limit)
                throw new InvalidDataException("Zu groß");
            target.Write(buffer, 0, read);
        }
        return target.ToArray();
    }
}

// Eigene Designs im Ordner von NovaOS
public sealed class DesignStore(string folder)
{
    private string Pictures => Path.Combine(folder, "images");

    public IReadOnlyList<Design> List()
    {
        if (!Directory.Exists(folder))
            return [];
        return Directory.EnumerateFiles(folder, "*.json")
            .Select(file => JsonFile.TryRead<Design>(file, out var design) ? design!.Normalized() : null)
            .OfType<Design>()
            .DistinctBy(design => design.Name, StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(design => design.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // Gleichnamige Designs werden ersetzt, das eigene Bild wird mitkopiert
    public Design Save(Design design)
    {
        design = design.Normalized();
        if (design.HasOwnPicture && !IsStored(design.Wallpaper))
        {
            var usable = DesignFile.IsPicture(design.Wallpaper) && File.Exists(design.Wallpaper) && new FileInfo(design.Wallpaper).Length <= DesignFile.MaxPicture;
            design = design with
            {
                Wallpaper = usable
                    ? DesignFile.Store(File.ReadAllBytes(design.Wallpaper), Path.GetExtension(design.Wallpaper).ToLowerInvariant(), Pictures)
                    : DesktopSettings.WallpaperAuto,
            };
        }
        JsonFile.Write(FileOf(design.Name), design);
        return design;
    }

    public Design Import(string path) => Save(DesignFile.Load(path, Pictures));

    public void Export(Design design, string path) => DesignFile.Save(path, design);

    // inUse = Bilder, die gerade noch als Hintergrund dienen
    public void Delete(string name, IEnumerable<string> inUse)
    {
        File.Delete(FileOf(name));
        if (!Directory.Exists(Pictures))
            return;
        var kept = List().Select(design => design.Wallpaper).Concat(inUse).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var picture in Directory.EnumerateFiles(Pictures).Where(picture => !kept.Contains(picture)))
            File.Delete(picture);
    }

    private bool IsStored(string path) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(Pictures) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private string FileOf(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|', '.']).ToHashSet();
        var safe = new string((Design.CleanName(name) ?? "Design").Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray());
        return Path.Combine(folder, safe.ToLowerInvariant() + ".json");
    }
}
