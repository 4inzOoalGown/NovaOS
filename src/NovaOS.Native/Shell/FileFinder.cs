using System.Runtime.InteropServices;
using NovaOS.Core.Search;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

// Dateisuche über den Windows-Index oder in den eigenen Ordnern
public static class FileFinder
{
    private const string Provider = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";
    private static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");

    public static List<FileHit> Find(string query, CancellationToken cancel, int limit = 6) =>
        QueryIndex(query, cancel) is { } indexed
            ? FileSearch.Rank(query, indexed, limit)
            : FileSearch.Scan(query, UserFolders(), cancel, limit);

    public static string? DownloadsFolder()
    {
        if (Shell32.SHGetKnownFolderPath(Downloads, 0, 0, out var path) != 0)
            return null;
        var folder = Marshal.PtrToStringUni(path);
        Marshal.FreeCoTaskMem(path);
        return folder;
    }

    public static List<string> UserFolders()
    {
        var folders = new[]
        {
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos,
        }.Select(Environment.GetFolderPath).ToList();
        folders.Add(DownloadsFolder() ?? "");
        return folders.Where(folder => folder.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // null = Index nicht verfügbar
    public static List<(string Path, bool IsFolder)>? QueryIndex(string query, CancellationToken cancel)
    {
        // Ordner auf anderen Laufwerken
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var moved = UserFolders().Where(folder => !folder.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        if (IndexQuery.Build(query, [profile, .. moved]) is not { } sql)
            return [];
        if (Type.GetTypeFromProgID("ADODB.Connection") is not { } type)
            return null;
        var objects = new List<object>();
        try
        {
            dynamic connection = Keep(Activator.CreateInstance(type)!);
            connection.CommandTimeout = 4;
            connection.Open(Provider);
            dynamic records = Keep(connection.Execute(sql));
            dynamic fields = Keep(records.Fields);
            dynamic path = Keep(fields.Item(0)), kind = Keep(fields.Item(1));
            var result = new List<(string, bool)>();
            while (!records.EOF)
            {
                cancel.ThrowIfCancellationRequested();
                if (path.Value is string found)
                    result.Add((found, kind.Value is string name && name.Equals("Directory", StringComparison.OrdinalIgnoreCase)));
                records.MoveNext();
            }
            records.Close();
            connection.Close();
            return result;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return null;
        }
        finally
        {
            foreach (var item in objects)
                if (Marshal.IsComObject(item))
                    Marshal.ReleaseComObject(item);
        }

        object Keep(object item)
        {
            objects.Add(item);
            return item;
        }
    }
}
