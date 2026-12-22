using System.Runtime.InteropServices;
using System.Text;
using NovaOS.Core.Apps;
using NovaOS.Core.Diagnostics;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

// Installierte Anwendungen
public static class InstalledApps
{
    public static AppCatalog Load()
    {
        var apps = new List<AppEntry>();
        try
        {
            apps.AddRange(FromAppsFolder());
        }
        catch (Exception error) when (error is COMException or InvalidCastException or NotImplementedException)
        {
            Log.Error("Anwendungsordner nicht lesbar, Startmenü wird verwendet", error);
        }
        if (apps.Count == 0)
            apps.AddRange(FromStartMenu());
        Log.Info($"{apps.Count} Anwendungen gefunden");
        return new AppCatalog(apps);
    }

    private static List<AppEntry> FromAppsFolder()
    {
        var result = new List<AppEntry>();
        if (Shell32.SHGetKnownFolderItem(Shell32.AppsFolder, 0, 0, typeof(IShellItem).GUID, out var found) != 0 || found is not IShellItem folder)
            return result;
        folder.BindToHandler(0, Shell32.EnumItems, typeof(IEnumShellItems).GUID, out var enumerator);
        var items = (IEnumShellItems)enumerator;
        while (items.Next(1, out var item, out var count) == 0 && count == 1 && item is not null)
        {
            var name = NameOf(item, Shell32.NormalDisplay);
            var id = NameOf(item, Shell32.ParentRelativeParsing);
            if (name is not null && id is not null)
                result.Add(new AppEntry(id, name, TargetOf(item)));
            Marshal.ReleaseComObject(item);
        }
        Marshal.ReleaseComObject(items);
        Marshal.ReleaseComObject(folder);
        return result;
    }

    private static IEnumerable<AppEntry> FromStartMenu()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var path = Environment.GetFolderPath(folder);
            if (path.Length == 0 || !Directory.Exists(path))
                continue;
            foreach (var link in Directory.EnumerateFiles(path, "*.lnk", options))
                yield return new AppEntry(link, Path.GetFileNameWithoutExtension(link), TargetOf(link), AppSource.Shortcut);
        }
    }

    private static string? NameOf(IShellItem item, uint kind)
    {
        item.GetDisplayName(kind, out var pointer);
        return Take(pointer);
    }

    private static string? TargetOf(IShellItem item) =>
        item is IShellItem2 details && details.GetString(PropertyKey.LinkTarget, out var pointer) == 0 ? Take(pointer) : null;

    public static string? TargetOf(string link)
    {
        var shortcut = new ShellLink();
        try
        {
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)shortcut).Load(link, 0);
            var path = new StringBuilder(1024);
            ((IShellLink)shortcut).GetPath(path, path.Capacity, 0, 0);
            return path.Length > 0 ? path.ToString() : null;
        }
        catch (Exception error) when (error is COMException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(shortcut);
        }
    }

    private static string? Take(nint pointer)
    {
        if (pointer == 0)
            return null;
        var text = Marshal.PtrToStringUni(pointer);
        Marshal.FreeCoTaskMem(pointer);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
