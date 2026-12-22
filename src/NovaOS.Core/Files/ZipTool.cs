using System.IO.Compression;

namespace NovaOS.Core.Files;

// ZIP-Dateien packen und entpacken
public static class ZipTool
{
    // Liefert den Pfad der neuen Datei
    public static string Pack(IReadOnlyList<string> paths, string folder, string name, IProgress<double>? progress, CancellationToken cancel)
    {
        var target = FileText.FreePath(folder, name);
        var files = paths.SelectMany(path => All(path).Select(item => (Path: item, Root: System.IO.Path.GetDirectoryName(path)!))).ToList();
        var total = Math.Max(1, files.Sum(file => File.Exists(file.Path) ? new FileInfo(file.Path).Length : 0));
        long done = 0;
        try
        {
            using var stream = new FileStream(target, FileMode.CreateNew);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
            foreach (var (path, root) in files)
            {
                cancel.ThrowIfCancellationRequested();
                var entryName = System.IO.Path.GetRelativePath(root, path).Replace('\\', '/');
                if (Directory.Exists(path))
                {
                    zip.CreateEntry(entryName + "/");
                    continue;
                }
                var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                var time = File.GetLastWriteTime(path);
                entry.LastWriteTime = time.Year is >= 1980 and < 2108 ? time : new DateTime(1980, 1, 1);
                using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var output = entry.Open();
                Copy(source, output, ref done, total, progress, cancel);
            }
            return target;
        }
        catch
        {
            File.Delete(target);
            throw;
        }
    }

    // Entpackt immer in einen neuen Ordner. Wirft InvalidDataException bei unzulässigen Pfaden
    public static string Unpack(string path, string folder, IProgress<double>? progress, CancellationToken cancel)
    {
        using var zip = ZipFile.OpenRead(path);
        var target = FileText.FreePath(folder, System.IO.Path.GetFileNameWithoutExtension(path));
        var root = System.IO.Path.GetFullPath(target) + System.IO.Path.DirectorySeparatorChar;
        var entries = zip.Entries.Select(entry => (Entry: entry, Path: System.IO.Path.GetFullPath(System.IO.Path.Combine(target, entry.FullName.Replace('\\', '/'))))).ToList();
        if (entries.Any(item => !(item.Path + System.IO.Path.DirectorySeparatorChar).StartsWith(root, StringComparison.OrdinalIgnoreCase) || item.Entry.FullName.Contains(':')))
            throw new InvalidDataException("Pfad außerhalb des Zielordners");
        var total = Math.Max(1, zip.Entries.Sum(entry => entry.Length));
        long done = 0;
        try
        {
            Directory.CreateDirectory(target);
            foreach (var (entry, file) in entries)
            {
                cancel.ThrowIfCancellationRequested();
                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                {
                    Directory.CreateDirectory(file);
                    continue;
                }
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
                using (var source = entry.Open())
                using (var output = new FileStream(file, FileMode.CreateNew))
                    Copy(source, output, ref done, total, progress, cancel);
                File.SetLastWriteTime(file, entry.LastWriteTime.LocalDateTime);
            }
            return target;
        }
        catch
        {
            if (Directory.Exists(target))
                Directory.Delete(target, recursive: true);
            throw;
        }
    }

    // Ordnerverknüpfungen nicht verfolgen
    private static IEnumerable<string> All(string path)
    {
        yield return path;
        if (!Directory.Exists(path) || new DirectoryInfo(path).LinkTarget is not null)
            yield break;
        foreach (var item in Directory.EnumerateFileSystemEntries(path).SelectMany(All))
            yield return item;
    }

    private static void Copy(Stream source, Stream target, ref long done, long total, IProgress<double>? progress, CancellationToken cancel)
    {
        var buffer = new byte[131072];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancel.ThrowIfCancellationRequested();
            target.Write(buffer, 0, read);
            done += read;
            progress?.Report(Math.Min(1, done / (double)total));
        }
    }
}
