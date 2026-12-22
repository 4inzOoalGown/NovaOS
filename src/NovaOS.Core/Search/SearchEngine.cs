using System.Globalization;
using NovaOS.Core.Apps;
using NovaOS.Core.Localization;
using NovaOS.Core.Windowing;

namespace NovaOS.Core.Search;

public enum SearchKind { Calculation, App, Setting, Window, File, Folder }

public sealed record SearchResult(SearchKind Kind, string Title, int Score, AppEntry? App = null, string? Target = null, string? Path = null, nint Window = 0);

// Sucht in Anwendungen, offenen Fenstern und Einstellungen und rechnet
public static class SearchEngine
{
    private static readonly string[] Uninstallers = ["uninstall", "deinstall"];

    public static List<SearchResult> Search(string query, AppCatalog catalog, Func<string, int>? launches = null, int limit = 12, CultureInfo? culture = null, IReadOnlyList<WindowInfo>? windows = null, Func<string, bool>? shows = null)
    {
        var results = new List<SearchResult>();
        if (string.IsNullOrWhiteSpace(query))
            return results;

        if (Calculator.TryEvaluate(query, out var value))
            results.Add(new SearchResult(SearchKind.Calculation, Calculator.Format(value, culture ?? CultureInfo.CurrentCulture), 2000));

        foreach (var app in catalog.Apps)
        {
            var score = TextMatch.Score(app.Name, query);
            if (score == 0 && app.TargetPath is { } path)
                score = TextMatch.Score(AppCatalog.FileName(path), query) / 2;
            if (score == 0)
                continue;
            if (Uninstallers.Any(word => app.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
                score /= 3;
            score += Math.Min(60, (launches?.Invoke(app.Id) ?? 0) * 6);
            results.Add(new SearchResult(SearchKind.App, app.Name, score, App: app));
        }

        foreach (var window in windows ?? [])
        {
            var score = TextMatch.Score(window.Title, query);
            if (score >= 600)
                results.Add(new SearchResult(SearchKind.Window, window.Title, score - 60, Window: window.Handle));
        }

        foreach (var link in SettingsIndex.Links.Where(link => shows?.Invoke(link.Target) ?? true))
        {
            var score = Math.Max(TextMatch.Score(link.Title, query),
                Texts.Get(link.KeywordsKey).Split(',', StringSplitOptions.TrimEntries).Max(word => TextMatch.Score(word, query) - 60));
            if (score >= 550)
                results.Add(new SearchResult(SearchKind.Setting, link.Title, score - (link.IsTool ? 0 : 100) + (link.IsNova ? 5 : 0), Target: link.Target));
        }

        return results.OrderByDescending(result => result.Score)
            .ThenBy(result => result.Title, StringComparer.CurrentCultureIgnoreCase)
            .Take(limit)
            .ToList();
    }
}
