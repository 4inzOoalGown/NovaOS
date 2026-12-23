using System.Text.RegularExpressions;
using NovaOS.Core.Monitoring;

namespace NovaOS.Core.Performance;

public enum BoostKind { None, Gaming, Ai }

// Ergebnis nach dem Schließen, Speicher in Byte
public sealed record BoostResult(BoostKind Kind, IReadOnlyList<string> Closed, IReadOnlyList<string> Left, long Freed, long? Before, long? After);

// Vom Benutzer gewählte Programme
public static partial class BoostPrograms
{
    // Gleich auch nach einem Update mit neuer Versionsnummer im Pfad
    public static bool Same(string first, string second) => Key(first).Equals(Key(second), StringComparison.OrdinalIgnoreCase);

    public static bool IsChosen(IEnumerable<string> chosen, string? path) => path is not null && chosen.Any(item => Same(item, path));

    public static List<string> Clean(IEnumerable<string>? chosen) =>
        (chosen ?? []).Where(path => !string.IsNullOrWhiteSpace(path)).DistinctBy(Key, StringComparer.OrdinalIgnoreCase).ToList();

    public static List<string> With(IEnumerable<string> chosen, string path, bool on)
    {
        var rest = chosen.Where(item => !Same(item, path));
        return on ? [.. rest, path] : [.. rest];
    }

    public static List<ProgramUsage> ToClose(IEnumerable<ProgramUsage> programs, IReadOnlyCollection<string> chosen, Func<string, bool> isKept) =>
        programs.Where(program => program is { CanEnd: true, Path: { } path } && IsChosen(chosen, path) && !isKept(path)).ToList();

    private static string Key(string path) => Version().Replace(path, "#");

    [GeneratedRegex(@"\d+(\.\d+)+")]
    private static partial Regex Version();
}
