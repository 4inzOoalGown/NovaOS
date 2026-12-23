using System.Text.Json.Serialization;

namespace NovaOS.Core.Gaming;

public enum GameSource { Steam, Epic, Xbox, BattleNet, Own }

// Target = Adresse oder Programm, Folder = Ort der Spieldateien
public sealed record Game(string Id, string Name, GameSource Source, string Target, string? Folder = null)
{
    public string? Arguments { get; init; }
    public string? Cover { get; init; }
    public string? Icon { get; init; }

    // Von der Plattform gezählt
    public TimeSpan? PlatformTime { get; init; }
    public DateTime? PlatformLast { get; init; }
}

public enum ModeChoice { Default, On, Off }

// Plan und Begleitprogramm null = wie eingestellt
public sealed record GameProfile(ModeChoice Mode = ModeChoice.Default, string? Plan = null, string? Companion = null);

// Durchschnitt und Spitze einer Spielrunde, null = kein Messwert
public sealed record GameSession(DateTime Start, long Seconds, double? Cpu, double? Gpu, double? Memory);

public sealed record GameData
{
    public bool Favorite { get; init; }
    public bool Hidden { get; init; }
    public long Seconds { get; init; }
    public DateTime? Last { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GameSession? Session { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GameProfile? Profile { get; init; }
}

public sealed record OwnGame(string Id, string Name, string Path, string? Arguments = null);

// Ordnen, Filtern und Erkennen laufender Spiele
public static class GameList
{
    private static readonly string[] Helpers = ["crash", "setup", "install", "redist", "easyanticheat", "beservice", "helper", "report"];

    public static TimeSpan? Time(Game game, GameData data) =>
        game.PlatformTime ?? (data.Seconds > 0 ? TimeSpan.FromSeconds(data.Seconds) : null);

    public static DateTime? Last(Game game, GameData data) =>
        game.PlatformLast is { } platform && (data.Last is not { } own || platform > own) ? platform : data.Last;

    public static List<Game> Arrange(IEnumerable<Game> games, Func<string, GameData> dataOf, GameSource? source, bool favorites, bool hidden, string filter)
    {
        var wanted = Search.TextMatch.Normalize(filter).Trim();
        return games.Select(game => (Game: game, Data: dataOf(game.Id)))
            .Where(item => item.Data.Hidden == hidden && (source is null || item.Game.Source == source) && (!favorites || item.Data.Favorite)
                && (wanted.Length == 0 || Search.TextMatch.Normalize(item.Game.Name).Contains(wanted, StringComparison.Ordinal)))
            .OrderByDescending(item => item.Data.Favorite).ThenByDescending(item => Last(item.Game, item.Data) ?? DateTime.MinValue)
            .ThenBy(item => item.Game.Name, StringComparer.CurrentCultureIgnoreCase).Select(item => item.Game).ToList();
    }

    // Laufendes Spiel am Programmpfad erkennen, preferred = bisheriges Spiel
    public static Game? Running(IReadOnlyList<Game> games, IReadOnlyCollection<string> programs, string? preferred = null)
    {
        Game? found = null;
        foreach (var program in programs)
        {
            var name = NameOf(program);
            var isHelper = Helpers.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase));
            var game = games.Where(game => Matches(game, program, isHelper)).MaxBy(game => game.Folder?.Length ?? int.MaxValue);
            if (game?.Id == preferred && game is not null)
                return game;
            found ??= game;
        }
        return found;
    }

    public static bool IsGame(IReadOnlyList<Game> games, string program) => games.Any(game => Matches(game, program, isHelper: false));

    private static bool Matches(Game game, string program, bool isHelper)
    {
        if (game.Folder is not { Length: > 3 } folder)
            return game.Source == GameSource.Own && program.Equals(game.Target, StringComparison.OrdinalIgnoreCase);
        var root = folder.TrimEnd('\\', '/');
        return !isHelper && program.Length > root.Length + 1 && program[root.Length] is '\\' or '/' && program.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static string NameOf(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
}
