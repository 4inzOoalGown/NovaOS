using System.Globalization;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using NovaOS.Core.Apps;

namespace NovaOS.Core.Gaming;

// Installierte Spiele aus den Dateien der Plattformen lesen
public static partial class Libraries
{
    private const int MaxFile = 32 << 20;
    private static readonly HashSet<string> SteamTools = ["228980"];

    public static List<Game> Steam(string root)
    {
        var games = new List<Game>();
        var played = SteamPlayed(root);
        var folders = new List<string> { root };
        if (ReadText(Path.Combine(root, "steamapps", "libraryfolders.vdf")) is { } text && Vdf.Parse(text)["libraryfolders"] is { } list)
            folders.AddRange(list.Children.Values.Select(entry => entry["path"]?.Text ?? entry.Text ?? "").Where(Path.IsPathFullyQualified));
        foreach (var library in folders.Select(folder => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))).Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (var file in Files(Path.Combine(library, "steamapps"), "appmanifest_*.acf"))
            {
                if (ReadText(file) is not { } manifest || Vdf.Parse(manifest)["AppState"] is not { } app)
                    continue;
                var (id, name, folder) = (app["appid"]?.Text ?? "", app["name"]?.Text ?? "", app["installdir"]?.Text ?? "");
                var isInstalled = int.TryParse(app["StateFlags"]?.Text, out var state) && (state & 4) != 0;
                if (!isInstalled || !uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _) || name.Length == 0 || !IsPlainName(folder) || SteamTools.Contains(id) || SteamTool().IsMatch(name))
                    continue;
                var (time, last) = played.GetValueOrDefault(id);
                games.Add(new Game($"steam:{id}", name, GameSource.Steam, $"steam://rungameid/{id}", Path.Combine(library, "steamapps", "common", folder))
                {
                    Cover = SteamCover(root, id), PlatformTime = time > 0 ? TimeSpan.FromMinutes(time) : null,
                    PlatformLast = last > 0 ? DateTimeOffset.FromUnixTimeSeconds(last).UtcDateTime : null,
                });
            }
        return Unique(games);
    }

    public static List<Game> Epic(string manifests)
    {
        var games = new List<Game>();
        foreach (var file in Files(manifests, "*.item"))
            try
            {
                if (ReadText(file) is not { } text)
                    continue;
                using var document = JsonDocument.Parse(text);
                var item = document.RootElement;
                var (name, app) = (Value(item, "DisplayName"), Value(item, "AppName"));
                var (space, catalog, folder) = (Value(item, "CatalogNamespace"), Value(item, "CatalogItemId"), Value(item, "InstallLocation"));
                var isGame = !item.TryGetProperty("AppCategories", out var categories) || categories.ValueKind != JsonValueKind.Array || categories.EnumerateArray().Any(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() == "games");
                var isPart = Value(item, "MainGameAppName") is { Length: > 0 } main && main != app;
                if (!isGame || isPart || name.Length == 0 || !EpicName().IsMatch(app) || !Directory.Exists(folder))
                    continue;
                var address = EpicName().IsMatch(space) && EpicName().IsMatch(catalog) ? $"{space}%3A{catalog}%3A{app}" : app;
                var program = Value(item, "LaunchExecutable");
                games.Add(new Game($"epic:{app}", name, GameSource.Epic, $"com.epicgames.launcher://apps/{address}?action=launch&silent=true", folder) { Icon = Inside(folder, program) });
            }
            catch (JsonException)
            {
            }
        return Unique(games);
    }

    // drives = Wurzeln der Laufwerke, apps = Startmenü-Einträge von Windows
    public static List<Game> Xbox(IEnumerable<string> drives, IReadOnlyList<AppEntry> apps)
    {
        var games = new List<Game>();
        foreach (var root in drives.SelectMany(drive => GamingRoots(drive).Prepend("XboxGames").Select(name => Path.Combine(drive, name))).Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (var folder in Folders(root))
            {
                var content = Path.Combine(folder, "Content");
                if (ReadText(Path.Combine(content, "MicrosoftGame.config")) is not { } text || ReadXml(text) is not { } game)
                    continue;
                var identity = game.Element("Identity")?.Attribute("Name")?.Value ?? "";
                var app = identity.Length == 0 ? null : apps.FirstOrDefault(app => app.Id.StartsWith(identity + "_", StringComparison.OrdinalIgnoreCase) && app.Id.Contains('!'));
                var starter = Path.Combine(content, "gamelaunchhelper.exe");
                var target = app is not null ? $@"shell:AppsFolder\{app.Id}" : File.Exists(starter) ? starter : null;
                if (target is null || identity.Length == 0)
                    continue;
                var look = game.Element("ShellVisuals");
                var title = look?.Attribute("DefaultDisplayName")?.Value;
                var name = string.IsNullOrWhiteSpace(title) || title.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) ? app?.Name ?? Path.GetFileName(folder) : title;
                var picture = look?.Attribute("Square480x480Logo")?.Value ?? look?.Attribute("StoreLogo")?.Value ?? "";
                games.Add(new Game($"xbox:{identity}", name, GameSource.Xbox, target, content) { Cover = Inside(content, picture) });
            }
        return Unique(games);
    }

    public sealed record UninstallEntry(string Name, string Publisher, string Command, string Folder, string Icon);

    public static List<Game> BattleNet(IEnumerable<UninstallEntry> entries) => Unique(entries
        .Where(entry => entry.Publisher.StartsWith("Blizzard", StringComparison.OrdinalIgnoreCase) || entry.Command.Contains("Blizzard Uninstaller", StringComparison.OrdinalIgnoreCase))
        .Where(entry => entry.Name.Length > 0 && entry.Name != "Battle.net" && Directory.Exists(entry.Folder))
        .Select(entry => (Entry: entry, Program: IconIndex().Replace(entry.Icon.Trim().Trim('"'), "").Trim('"')))
        .Where(item => item.Program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(item.Program))
        .Select(item => new Game($"battlenet:{item.Entry.Name.ToLowerInvariant()}", item.Entry.Name, GameSource.BattleNet, item.Program, item.Entry.Folder) { Icon = item.Program }).ToList());

    // Ordner der Xbox-App aus der Datei .GamingRoot
    private static IEnumerable<string> GamingRoots(string drive)
    {
        try
        {
            var file = Path.Combine(drive, ".GamingRoot");
            if (!File.Exists(file) || new FileInfo(file).Length > 65536)
                return [];
            var bytes = File.ReadAllBytes(file);
            return bytes.Length < 10 || !bytes.AsSpan(0, 4).SequenceEqual("RGBX"u8) ? []
                : Encoding.Unicode.GetString(bytes, 8, (bytes.Length - 8) & ~1).Split('\0', StringSplitOptions.RemoveEmptyEntries)
                    .Select(path => path.Trim('\\', '/')).Where(IsPlainName).ToList();
        }
        catch (Exception error) when (IsExpected(error))
        {
            return [];
        }
    }

    private static Dictionary<string, (long Minutes, long Last)> SteamPlayed(string root)
    {
        var file = Folders(Path.Combine(root, "userdata")).Select(folder => Path.Combine(folder, "config", "localconfig.vdf")).Where(File.Exists).MaxBy(File.GetLastWriteTimeUtc);
        if (file is null || ReadText(file) is not { } text || Vdf.Parse(text)["UserLocalConfigStore", "Software", "Valve", "Steam", "apps"] is not { } apps)
            return [];
        static long Number(VdfNode? node) => long.TryParse(node?.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value < 1L << 34 ? value : 0;
        return apps.Children.ToDictionary(pair => pair.Key, pair => (Number(pair.Value["Playtime"]), Number(pair.Value["LastPlayed"])));
    }

    private static string? SteamCover(string root, string id)
    {
        var cache = Path.Combine(root, "appcache", "librarycache");
        string[] places = [Path.Combine(cache, $"{id}_library_600x900.jpg"), Path.Combine(cache, id, "library_600x900.jpg")];
        return places.FirstOrDefault(File.Exists) ?? Folders(Path.Combine(cache, id)).Select(folder => Path.Combine(folder, "library_600x900.jpg")).FirstOrDefault(File.Exists);
    }

    private static List<Game> Unique(List<Game> games) => games.DistinctBy(game => game.Id, StringComparer.OrdinalIgnoreCase).ToList();

    private static string Value(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static bool IsPlainName(string name) => name.Length > 0 && name is not ("." or "..") && name.IndexOfAny(['\\', '/', ':', '\0']) < 0;

    // Datei im Ordner, null = fehlt oder liegt außerhalb
    private static string? Inside(string folder, string relative)
    {
        if (relative.Length == 0 || relative.Contains('\0'))
            return null;
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar)));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
    }

    private static XElement? ReadXml(string text)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var root = XElement.Load(reader);
            foreach (var element in root.DescendantsAndSelf())
                element.Name = element.Name.LocalName;
            return root;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static string? ReadText(string file)
    {
        try
        {
            return new FileInfo(file) is { Exists: true, Length: < MaxFile } ? File.ReadAllText(file) : null;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return null;
        }
    }

    private static string[] Files(string folder, string pattern) => List(folder, () => Directory.GetFiles(folder, pattern));

    private static string[] Folders(string folder) => List(folder, () => Directory.GetDirectories(folder));

    private static string[] List(string folder, Func<string[]> read)
    {
        try
        {
            return Directory.Exists(folder) ? read() : [];
        }
        catch (Exception error) when (IsExpected(error))
        {
            return [];
        }
    }

    private static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or SecurityException;

    [GeneratedRegex(@"^(Proton |Steam Linux Runtime|Steamworks )")] private static partial Regex SteamTool();
    [GeneratedRegex(@"^[\w.\-]+$")] private static partial Regex EpicName();
    [GeneratedRegex(@",-?\d+$")] private static partial Regex IconIndex();
}
