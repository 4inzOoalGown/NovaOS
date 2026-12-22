using NovaOS.Core.Settings;

namespace NovaOS.Core.Apps;

// Angeheftete Anwendungen und Ordner im Startmenü. Jede Änderung liefert eine neue Liste.
public static class PinBoard
{
    public const string FolderPrefix = "folder:";
    public const int MaxName = 40;

    // Nur Anwendungen, auch die in Ordnern
    public static IEnumerable<PinnedApp> Flatten(IEnumerable<PinnedApp> pins) => pins.SelectMany(pin => pin.Apps ?? [pin]);

    public static bool Contains(IEnumerable<PinnedApp> pins, string id) => Flatten(pins).Any(pin => Same(pin.Id, id));

    public static PinnedApp? FolderOf(IEnumerable<PinnedApp> pins, string appId) =>
        pins.FirstOrDefault(pin => pin.Apps?.Any(app => Same(app.Id, appId)) == true);

    public static List<PinnedApp> Add(IReadOnlyList<PinnedApp> pins, string id, string name) =>
        Contains(pins, id) ? pins.ToList() : [.. pins, new PinnedApp(id, name)];

    // Anwendung überall entfernen; ein Ordner wird aufgelöst und gibt seine Anwendungen zurück
    public static List<PinnedApp> Remove(IReadOnlyList<PinnedApp> pins, string id)
    {
        var result = new List<PinnedApp>();
        foreach (var pin in pins)
        {
            if (pin.Apps is null)
            {
                if (!Same(pin.Id, id))
                    result.Add(pin);
            }
            else if (Same(pin.Id, id))
                result.AddRange(pin.Apps);
            else
                result.AddRange(Shrunk(pin, pin.Apps.Where(app => !Same(app.Id, id)).ToList()));
        }
        return result;
    }

    // Eintrag der obersten Ebene an eine neue Stelle
    public static List<PinnedApp> Move(IReadOnlyList<PinnedApp> pins, string id, int index)
    {
        var result = pins.ToList();
        var from = result.FindIndex(pin => Same(pin.Id, id));
        if (from < 0)
            return result;
        var pin = result[from];
        result.RemoveAt(from);
        result.Insert(Math.Clamp(index, 0, result.Count), pin);
        return result;
    }

    public static List<PinnedApp> MoveInFolder(IReadOnlyList<PinnedApp> pins, string folderId, string appId, int index) =>
        pins.Select(pin => Same(pin.Id, folderId) && pin.Apps is not null ? pin with { Apps = Move(pin.Apps, appId, index) } : pin).ToList();

    // Anwendung auf eine andere ziehen bildet einen Ordner, auf einen Ordner legt sie hinein
    public static List<PinnedApp> Group(IReadOnlyList<PinnedApp> pins, string sourceId, string targetId, string folderName, Func<string>? newId = null)
    {
        var source = Flatten(pins).FirstOrDefault(pin => Same(pin.Id, sourceId));
        var target = pins.FirstOrDefault(pin => Same(pin.Id, targetId));
        if (source is null || target is null || Same(sourceId, targetId) || target.Apps?.Any(app => Same(app.Id, sourceId)) == true)
            return pins.ToList();
        var result = Remove(pins, sourceId);
        var at = result.FindIndex(pin => Same(pin.Id, targetId));
        if (at < 0)
            return pins.ToList();
        result[at] = target.Apps is null
            ? new PinnedApp(FolderPrefix + (newId?.Invoke() ?? Guid.NewGuid().ToString("N")), CleanName(folderName) ?? target.Name, [target, source])
            : target with { Apps = [.. target.Apps, source] };
        return result;
    }

    // Anwendung aus ihrem Ordner zurück auf die oberste Ebene, direkt dahinter
    public static List<PinnedApp> Ungroup(IReadOnlyList<PinnedApp> pins, string appId)
    {
        var result = new List<PinnedApp>();
        foreach (var pin in pins)
        {
            if (pin.Apps?.FirstOrDefault(app => Same(app.Id, appId)) is not { } app)
            {
                result.Add(pin);
                continue;
            }
            result.AddRange(Shrunk(pin, pin.Apps.Where(other => other != app).ToList()));
            result.Add(app);
        }
        return result;
    }

    public static List<PinnedApp> Rename(IReadOnlyList<PinnedApp> pins, string folderId, string name) =>
        CleanName(name) is { } clean
            ? pins.Select(pin => Same(pin.Id, folderId) && pin.Apps is not null ? pin with { Name = clean } : pin).ToList()
            : pins.ToList();

    // Ungültiges und Doppeltes entfernen, Ordner nie verschachtelt
    public static List<PinnedApp> Clean(IEnumerable<PinnedApp?>? pins, bool folders)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<PinnedApp>();
        foreach (var pin in pins ?? [])
        {
            if (string.IsNullOrWhiteSpace(pin?.Id) || string.IsNullOrWhiteSpace(pin.Name))
                continue;
            if (pin.Apps is null)
            {
                if (!pin.Id.StartsWith(FolderPrefix, StringComparison.OrdinalIgnoreCase) && seen.Add(pin.Id))
                    result.Add(pin);
                continue;
            }
            var apps = pin.Apps.Where(app => !string.IsNullOrWhiteSpace(app?.Id) && !string.IsNullOrWhiteSpace(app.Name) && app.Apps is null
                && !app.Id.StartsWith(FolderPrefix, StringComparison.OrdinalIgnoreCase) && seen.Add(app.Id)).ToList();
            if (!folders || !pin.Id.StartsWith(FolderPrefix, StringComparison.OrdinalIgnoreCase) || !seen.Add(pin.Id))
                result.AddRange(apps);
            else
                result.AddRange(Shrunk(pin with { Name = CleanName(pin.Name) ?? pin.Name }, apps));
        }
        return result;
    }

    public static string? CleanName(string? name)
    {
        var clean = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length == 0 ? null : clean.Length > MaxName ? clean[..MaxName].TrimEnd() : clean;
    }

    // Ein Ordner braucht mindestens zwei Anwendungen
    private static IEnumerable<PinnedApp> Shrunk(PinnedApp folder, List<PinnedApp> apps) =>
        apps.Count >= 2 ? [folder with { Apps = apps }] : apps;

    private static bool Same(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);
}

public sealed record AppCategory(string Name, List<string> Apps);

// Eigene Kategorien für „Alle Apps“
public static class Categories
{
    public const int MaxName = 30, MaxCount = 12;

    public static bool Has(IEnumerable<AppCategory> categories, string name, string appId) =>
        Find(categories, name)?.Apps.Contains(appId, StringComparer.OrdinalIgnoreCase) == true;

    public static AppCategory? Find(IEnumerable<AppCategory> categories, string name) =>
        categories.FirstOrDefault(category => category.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));

    public static List<AppCategory> Add(IReadOnlyList<AppCategory> categories, string? name) =>
        CleanName(name) is { } clean && Find(categories, clean) is null && categories.Count < MaxCount
            ? [.. categories, new AppCategory(clean, [])]
            : categories.ToList();

    public static List<AppCategory> Rename(IReadOnlyList<AppCategory> categories, string name, string? newName) =>
        CleanName(newName) is { } clean && (Find(categories, clean) is null || clean.Equals(name, StringComparison.CurrentCultureIgnoreCase))
            ? categories.Select(category => category.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase) ? category with { Name = clean } : category).ToList()
            : categories.ToList();

    public static List<AppCategory> Remove(IReadOnlyList<AppCategory> categories, string name) =>
        categories.Where(category => !category.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)).ToList();

    public static List<AppCategory> Toggle(IReadOnlyList<AppCategory> categories, string name, string appId) => categories.Select(category =>
        !category.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase) ? category
        : category.Apps.Contains(appId, StringComparer.OrdinalIgnoreCase)
            ? category with { Apps = category.Apps.Where(app => !app.Equals(appId, StringComparison.OrdinalIgnoreCase)).ToList() }
            : category with { Apps = [.. category.Apps, appId] }).ToList();

    public static List<AppCategory> Clean(IEnumerable<AppCategory?>? categories)
    {
        var result = new List<AppCategory>();
        foreach (var category in categories ?? [])
            if (CleanName(category?.Name) is { } name && Find(result, name) is null && result.Count < MaxCount)
                result.Add(new AppCategory(name, (category!.Apps ?? []).Where(app => !string.IsNullOrWhiteSpace(app)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()));
        return result;
    }

    public static string? CleanName(string? name)
    {
        var clean = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length == 0 ? null : clean.Length > MaxName ? clean[..MaxName].TrimEnd() : clean;
    }
}
