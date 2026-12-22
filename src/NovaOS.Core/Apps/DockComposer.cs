using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;

namespace NovaOS.Core.Apps;

public sealed record DockGroup(string Key, string Name, AppEntry? App, bool IsPinned, IReadOnlyList<WindowInfo> Windows)
{
    public string? ExePath => App?.TargetPath ?? Windows.FirstOrDefault()?.ExePath;
}

// Fasst angeheftete Anwendungen und offene Fenster zusammen
public static class DockComposer
{
    public static List<DockGroup> Compose(IReadOnlyList<PinnedApp> pinned, IReadOnlyList<WindowInfo> windows, AppCatalog catalog, IReadOnlyList<string>? previous = null)
    {
        var pinnedIds = pinned.Select(app => app.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var groups = new Dictionary<string, (AppEntry? App, List<WindowInfo> Windows)>(StringComparer.OrdinalIgnoreCase);
        foreach (var window in windows)
        {
            var app = catalog.Match(window, pinnedIds);
            var key = app?.Id ?? window.AppId ?? window.ExePath ?? $"hwnd:{window.Handle}";
            if (!groups.TryGetValue(key, out var group))
                groups[key] = group = (app, []);
            group.Windows.Add(window);
        }

        var result = new List<DockGroup>();
        foreach (var pin in pinned)
        {
            var found = groups.Remove(pin.Id, out var group);
            result.Add(new DockGroup(pin.Id, pin.Name, catalog.Find(pin.Id), true, found ? Sorted(group.Windows) : []));
        }

        var order = (previous ?? []).Select((key, index) => (key, index))
            .DistinctBy(item => item.key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(item => item.key, item => item.index, StringComparer.OrdinalIgnoreCase);
        result.AddRange(groups
            .OrderBy(pair => order.GetValueOrDefault(pair.Key, int.MaxValue))
            .ThenBy(pair => pair.Value.Windows.Min(window => window.Handle))
            .Select(pair => new DockGroup(pair.Key, DisplayName(pair.Value.App, pair.Value.Windows[0]), pair.Value.App, false, Sorted(pair.Value.Windows))));
        return result;
    }

    // Neue Reihenfolge nach dem Ziehen
    public static List<PinnedApp> Reorder(IReadOnlyList<PinnedApp> pinned, string id, int index)
    {
        var result = pinned.ToList();
        var from = result.FindIndex(app => app.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (from < 0)
            return result;
        var app = result[from];
        result.RemoveAt(from);
        result.Insert(Math.Clamp(index, 0, result.Count), app);
        return result;
    }

    private static List<WindowInfo> Sorted(IEnumerable<WindowInfo> windows) => windows.OrderBy(window => window.Handle).ToList();

    private static string DisplayName(AppEntry? app, WindowInfo window)
    {
        if (app is not null)
            return app.Name;
        if (window.ExePath is null)
            return window.Title;
        var file = AppCatalog.FileName(window.ExePath);
        return file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;
    }
}
