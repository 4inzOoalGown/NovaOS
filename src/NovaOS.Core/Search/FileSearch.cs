using System.Security;

namespace NovaOS.Core.Search;

public sealed record FileHit(string Path, bool IsFolder, int Score);

// Sucht Dateien und Ordner nach ihrem Namen
public static class FileSearch
{
    public const int MinScore = 550;
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase) { "node_modules", "AppData", "$RECYCLE.BIN" };
    private static readonly HashSet<string> Links = new(StringComparer.OrdinalIgnoreCase) { ".lnk", ".url" };

    // Breitensuche in Ordnern
    public static List<FileHit> Scan(string query, IEnumerable<string> roots, CancellationToken cancel, int limit = 6, int maxEntries = 50000, int maxDepth = 5)
    {
        var hits = new List<FileHit>();
        var queue = new Queue<(string Path, int Depth)>(roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).Select(root => (root, 0)));
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };
        var seen = 0;
        while (queue.Count > 0 && seen < maxEntries)
        {
            cancel.ThrowIfCancellationRequested();
            var (folder, depth) = queue.Dequeue();
            try
            {
                foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
                {
                    if (++seen > maxEntries)
                        break;
                    if (entry.Name.StartsWith('.') || Skipped.Contains(entry.Name))
                        continue;
                    var isFolder = (entry.Attributes & FileAttributes.Directory) != 0;
                    if (isFolder && depth < maxDepth && ((entry.Attributes & FileAttributes.ReparsePoint) == 0 || entry.LinkTarget is null))
                        queue.Enqueue((entry.FullName, depth + 1));
                    var score = Score(entry.Name, isFolder, query);
                    if (score >= MinScore)
                        hits.Add(new FileHit(entry.FullName, isFolder, score - depth * 5));
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
            {
            }
        }
        return Best(hits, limit);
    }

    // Treffer aus dem Windows-Suchindex bewerten
    public static List<FileHit> Rank(string query, IEnumerable<(string Path, bool IsFolder)> candidates, int limit = 6) => Best(candidates
        .Where(candidate => !Links.Contains(Path.GetExtension(candidate.Path)) && !candidate.Path.Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase))
        .Select(candidate => new FileHit(candidate.Path, candidate.IsFolder, Score(NameOf(candidate.Path), candidate.IsFolder, query)))
        .Where(hit => hit.Score >= MinScore), limit);

    public static int Score(string name, bool isFolder, string query) =>
        isFolder ? TextMatch.Score(name, query) : Math.Max(TextMatch.Score(name, query), TextMatch.Score(Path.GetFileNameWithoutExtension(name), query));

    // Auch für Windows-Pfade unter Linux
    public static string NameOf(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];

    public static string FolderOf(string path) => path.LastIndexOfAny(['\\', '/']) is > 0 and var end ? path[..end] : "";

    private static List<FileHit> Best(IEnumerable<FileHit> hits, int limit) => hits
        .DistinctBy(hit => hit.Path, StringComparer.OrdinalIgnoreCase)
        .OrderByDescending(hit => hit.Score)
        .ThenBy(hit => hit.Path.Length)
        .ThenBy(hit => hit.Path, StringComparer.OrdinalIgnoreCase)
        .Take(limit)
        .ToList();
}

// Abfrage an den Suchindex von Windows
public static class IndexQuery
{
    private const int MaxWords = 6, MaxLength = 40;

    // null = nichts Suchbares
    public static string? Build(string query, IReadOnlyList<string> folders, int top = 40)
    {
        var words = Words(query);
        if (words.Count == 0 || words.Sum(word => word.Length) < 2)
            return null;
        var condition = string.Join(" AND ", words.Select(word => $"\"{word}*\""));
        var scopes = string.Join(" OR ", folders.DefaultIfEmpty("").Select(folder => $"SCOPE='file:{folder.Replace('\\', '/').Replace("'", "''")}'"));
        return $"SELECT TOP {top} System.ItemPathDisplay, System.ItemType FROM SystemIndex " +
            $"WHERE ({scopes}) AND CONTAINS(System.FileName, '{condition}') ORDER BY System.Search.Rank DESC";
    }

    // Nur Buchstaben und Ziffern
    public static List<string> Words(string query)
    {
        var words = new List<string>();
        var start = -1;
        for (var index = 0; index <= query.Length; index++)
        {
            var inside = index < query.Length && char.IsLetterOrDigit(query[index]);
            if (inside && start < 0)
                start = index;
            if (inside || start < 0)
                continue;
            words.Add(query[start..Math.Min(index, start + MaxLength)]);
            start = -1;
        }
        return words.Take(MaxWords).ToList();
    }
}
