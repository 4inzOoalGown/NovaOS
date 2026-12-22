using System.Text.Json;

namespace NovaOS.Core.Updates;

public sealed record NovaRelease(string Version, string Page, DateTime? Published);

// Veröffentlichte Versionen von NovaOS auf GitHub
public static class NovaReleases
{
    public const string Address = "https://api.github.com/repos/4inzOoalGown/NovaOS/releases?per_page=20";
    private const string Pages = "https://github.com/4inzOoalGown/NovaOS/";

    // Neueste gültige Version, null = keine
    public static NovaRelease? Newest(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new JsonException();
        NovaRelease? newest = null;
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || (item.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True))
                continue;
            var version = Text(item, "tag_name")?.TrimStart('v');
            var page = Text(item, "html_url");
            if (version is null || Parse(version) is null || page?.StartsWith(Pages, StringComparison.OrdinalIgnoreCase) != true)
                continue;
            if (newest is null || Compare(version, newest.Version) > 0)
                newest = new NovaRelease(version, page, Text(item, "published_at") is { } time && DateTimeOffset.TryParse(time, System.Globalization.CultureInfo.InvariantCulture, out var date) ? date.UtcDateTime : null);
        }
        return newest;
    }

    public static bool IsNewer(string candidate, string current) => Parse(candidate) is not null && Parse(current) is not null && Compare(candidate, current) > 0;

    private static int Compare(string one, string two)
    {
        var (left, right) = (Parse(one)!.Value, Parse(two)!.Value);
        var order = left.Number.CompareTo(right.Number);
        if (order != 0 || left.Suffix == right.Suffix)
            return order;
        return left.Suffix.Length == 0 ? 1 : right.Suffix.Length == 0 ? -1 : string.CompareOrdinal(left.Suffix, right.Suffix);
    }

    private static (Version Number, string Suffix)? Parse(string text) =>
        text.Split('+')[0].Split('-', 2) is var parts && parts[0].Count(c => c == '.') == 2 && Version.TryParse(parts[0], out var number)
            ? (number, parts.Length > 1 ? parts[1].ToLowerInvariant() : "") : null;

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
