using System.Security;

namespace NovaOS.Core.Cleaning;

public sealed record CleanFile(string Path, long Size);

// MinAge = Mindestalter der Dateien
public sealed record CleanArea(string Id, IReadOnlyList<string> Roots, TimeSpan MinAge, bool Suggested);

public sealed record CleanScan(CleanArea Area, IReadOnlyList<CleanFile> Files)
{
    public long Size => Files.Sum(file => file.Size);
}

public sealed record CleanResult(int Deleted, long Freed, int Skipped);

// Entbehrliche Dateien finden und nach Zustimmung löschen
public static class Cleaner
{
    public static CleanScan Scan(CleanArea area, IReadOnlyList<string> personal, DateTime now, CancellationToken cancel)
    {
        var files = new List<CleanFile>();
        foreach (var root in area.Roots.Where(root => IsSafe(root, personal) && Directory.Exists(root) && !IsLink(new DirectoryInfo(root))))
            Collect(new DirectoryInfo(root), now - area.MinAge, files, cancel);
        return new CleanScan(area, files);
    }

    public static CleanResult Delete(CleanScan scan, IReadOnlyList<string> personal, IProgress<double>? progress, CancellationToken cancel)
    {
        var (deleted, freed, skipped) = (0, 0L, 0);
        var roots = scan.Area.Roots.Where(root => IsSafe(root, personal)).ToList();
        for (var index = 0; index < scan.Files.Count; index++)
        {
            if (cancel.IsCancellationRequested)
                break;
            var file = scan.Files[index];
            try
            {
                var info = new FileInfo(file.Path);
                if (!info.Exists || Touched(info) > DateTime.UtcNow - scan.Area.MinAge || !roots.Any(root => IsInside(info.FullName, root) && !HasLink(info, root)))
                    skipped++;
                else
                {
                    info.Delete();
                    (deleted, freed) = (deleted + 1, freed + file.Size);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
            {
                skipped++;
            }
            progress?.Report((index + 1) / (double)scan.Files.Count);
        }
        foreach (var root in roots.Where(Directory.Exists))
            RemoveEmpty(new DirectoryInfo(root), scan.Area.MinAge, isRoot: true);
        return new CleanResult(deleted, freed, skipped);
    }

    // Kein Laufwerk, kein persönlicher Ordner und nichts darüber
    public static bool IsSafe(string root, IReadOnlyList<string> personal)
    {
        if (!System.IO.Path.IsPathFullyQualified(root))
            return false;
        var full = Trim(System.IO.Path.GetFullPath(root));
        var depth = full.Split([System.IO.Path.DirectorySeparatorChar, '/'], StringSplitOptions.RemoveEmptyEntries).Length;
        return depth >= 3 && !personal.Where(folder => folder.Length > 0).Any(folder => IsInside(Trim(System.IO.Path.GetFullPath(folder)), full) || Trim(System.IO.Path.GetFullPath(folder)).Equals(full, StringComparison.OrdinalIgnoreCase));
    }

    // Größte Dateien, nur zur Ansicht
    public static List<CleanFile> Largest(IEnumerable<string> folders, int count, long minimum, CancellationToken cancel)
    {
        var files = new List<CleanFile>();
        foreach (var folder in folders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            Collect(new DirectoryInfo(folder), DateTime.MaxValue, files, cancel, minimum);
        return files.DistinctBy(file => file.Path, StringComparer.OrdinalIgnoreCase).OrderByDescending(file => file.Size).Take(count).ToList();
    }

    private static void Collect(DirectoryInfo folder, DateTime before, List<CleanFile> files, CancellationToken cancel, long minimum = 0)
    {
        cancel.ThrowIfCancellationRequested();
        try
        {
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                if (IsLink(entry))
                    continue;
                if (entry is DirectoryInfo child)
                    Collect(child, before, files, cancel, minimum);
                else if (entry is FileInfo file && Touched(file) <= before && file.Length >= minimum)
                    files.Add(new CleanFile(file.FullName, file.Length));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
        }
    }

    private static void RemoveEmpty(DirectoryInfo folder, TimeSpan age, bool isRoot)
    {
        try
        {
            var old = folder.LastWriteTimeUtc <= DateTime.UtcNow - age;
            foreach (var child in folder.EnumerateDirectories().Where(child => !IsLink(child)).ToArray())
                RemoveEmpty(child, age, isRoot: false);
            if (!isRoot && old && !folder.EnumerateFileSystemInfos().Any())
                folder.Delete();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
        }
    }

    private static bool HasLink(FileInfo file, string root)
    {
        if (IsLink(file))
            return true;
        for (var folder = file.Directory; folder is not null && IsInside(folder.FullName, root); folder = folder.Parent)
            if (IsLink(folder))
                return true;
        return false;
    }

    // Entpackte Dateien tragen oft ein altes Änderungsdatum
    private static DateTime Touched(FileInfo file) =>
        OperatingSystem.IsWindows() && file.CreationTimeUtc > file.LastWriteTimeUtc ? file.CreationTimeUtc : file.LastWriteTimeUtc;

    private static bool IsLink(FileSystemInfo entry) => (entry.Attributes & FileAttributes.ReparsePoint) != 0 && entry.LinkTarget is not null;

    private static bool IsInside(string path, string root) => path.StartsWith(Trim(System.IO.Path.GetFullPath(root)) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static string Trim(string path) => path.TrimEnd('\\', '/');
}
