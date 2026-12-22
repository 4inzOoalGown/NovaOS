using NovaOS.Core.Windowing;

namespace NovaOS.Core.Apps;

// Alle bekannten Anwendungen mit schnellem Zugriff
public sealed class AppCatalog
{
    public const string ExplorerId = "Microsoft.Windows.Explorer";
    public static readonly AppCatalog Empty = new([]);

    private readonly Dictionary<string, AppEntry> _byId;
    private readonly ILookup<string, AppEntry> _byTarget;

    public AppCatalog(IEnumerable<AppEntry> apps)
    {
        Apps = apps.Where(app => !string.IsNullOrWhiteSpace(app.Id) && !string.IsNullOrWhiteSpace(app.Name))
            .DistinctBy(app => app.Id, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(app => (app.Name.ToUpperInvariant(), app.TargetPath?.ToUpperInvariant() ?? app.Id))
            .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        _byId = Apps.ToDictionary(app => app.Id, StringComparer.OrdinalIgnoreCase);
        _byTarget = Apps.Where(app => !string.IsNullOrEmpty(app.TargetPath))
            .ToLookup(app => app.TargetPath!, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<AppEntry> Apps { get; }

    public AppEntry? Find(string? id) => id is not null && _byId.TryGetValue(id, out var app) ? app : null;

    // Anwendung zu einem Fenster
    public AppEntry? Match(WindowInfo window, IReadOnlySet<string>? preferred = null)
    {
        if (Find(window.AppId) is { } exact)
            return exact;
        if (window.ExePath is null)
            return null;
        var candidates = _byTarget[window.ExePath].ToArray();
        if (candidates.Length > 0)
            return candidates.FirstOrDefault(app => preferred?.Contains(app.Id) == true) ?? candidates[0];
        return FileName(window.ExePath).Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) ? Find(ExplorerId) : null;
    }

    // Vorauswahl beim ersten Start
    public IEnumerable<AppEntry> Suggested(IEnumerable<string> ids) => ids.Select(Find).OfType<AppEntry>();

    // Unabhängig vom Betriebssystem, auf dem getestet wird
    public static string FileName(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
}
