using System.Security.Cryptography;

namespace NovaOS.Core.Setup;

public enum SetupStep { Check, Copy, Replace, Register, Undo, Delete }

public sealed record SetupProgress(SetupStep Step, double Share, string? File = null);

// Kopiert ein Paket in den Programmordner. Bis Commit lässt sich alles zurücknehmen
public sealed class PackageInstaller(string source, string target, Package package, IProgress<SetupProgress>? progress = null)
{
    public const string WorkFolder = ".setup";

    private readonly string _work = Path.Combine(target, WorkFolder);
    private readonly List<(string Path, string? Old)> _replaced = [];
    private IReadOnlyList<PackageFile> _obsolete = [];
    private bool _created;

    // Zahl der geschriebenen Dateien
    public int Run(CancellationToken token = default)
    {
        _created = !Directory.Exists(target);
        try
        {
            Directory.CreateDirectory(target);
            ClearWork();
            long done = 0;
            var needed = package.Damaged(target, size => Report(SetupStep.Check, done += size, package.Size), token);
            Stage(needed, token);
            token.ThrowIfCancellationRequested();
            var previous = Package.Read(target);
            for (var index = 0; index < needed.Count; index++)
            {
                Report(SetupStep.Replace, index, needed.Count, needed[index].Path);
                Replace(needed[index].Path, Staged(needed[index]));
            }
            var current = package.Files.Select(file => file.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _obsolete = previous?.Files.Where(file => !current.Contains(file.Path)).ToList() ?? [];
            foreach (var old in _obsolete)
                Replace(old.Path, null);
            package.Write(_work);
            Replace(Package.FileName, Path.Combine(_work, Package.FileName));
            return needed.Count;
        }
        catch
        {
            Rollback();
            throw;
        }
    }

    public void Commit()
    {
        _replaced.Clear();
        ClearWork();
        RemoveEmptyFolders(target, [.. package.Files, .. _obsolete]);
    }

    public void Rollback()
    {
        var complete = true;
        for (var index = _replaced.Count - 1; index >= 0; index--)
        {
            var (path, old) = _replaced[index];
            complete &= Try(() =>
            {
                if (File.Exists(path))
                    MoveAway(path);
                if (old is not null)
                    File.Move(old, path);
            });
        }
        _replaced.Clear();
        if (complete)
            ClearWork();
        if (_created)
            RemoveEmptyFolders(target, package.Files);
    }

    // Löscht nur Dateien aus der Liste. Rückgabe = nicht löschbare Dateien
    public static IReadOnlyList<string> Delete(string folder, Package package, IProgress<SetupProgress>? progress = null)
    {
        var left = new List<string>();
        for (var index = 0; index < package.Files.Count; index++)
        {
            var file = package.Files[index];
            progress?.Report(new SetupProgress(SetupStep.Delete, (double)index / package.Files.Count, file.Path));
            if (!Try(() => DeleteFile(Package.At(folder, file))))
                left.Add(file.Path);
        }
        Try(() => Directory.Delete(Path.Combine(folder, WorkFolder), recursive: true));
        if (left.Count == 0 && !Try(() => DeleteFile(Path.Combine(folder, Package.FileName))))
            left.Add(Package.FileName);
        RemoveEmptyFolders(folder, package.Files);
        return left;
    }

    private void Stage(IReadOnlyList<PackageFile> files, CancellationToken token)
    {
        var total = files.Sum(file => file.Size);
        long done = 0;
        var buffer = new byte[1 << 20];
        foreach (var file in files)
        {
            var path = Staged(file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var from = new FileStream(Package.At(source, file), FileMode.Open, FileAccess.Read, FileShare.Read, 1))
            using (var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                int read;
                while ((read = from.Read(buffer)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    to.Write(buffer, 0, read);
                    hash.AppendData(buffer, 0, read);
                    Report(SetupStep.Copy, done += read, total, file.Path);
                }
                to.Flush(flushToDisk: true);
            }
            if (Convert.ToHexStringLower(hash.GetHashAndReset()) != file.Hash)
                throw new InvalidDataException(file.Path);
        }
    }

    // staged null = nur entfernen
    private void Replace(string name, string? staged)
    {
        var path = Path.Combine(target, name.Replace('/', Path.DirectorySeparatorChar));
        string? old = null;
        if (File.Exists(path))
            old = MoveAway(path);
        _replaced.Add((path, old));
        if (staged is null)
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Move(staged, path);
    }

    // Umbenennen geht auch bei laufenden Programmen
    private string MoveAway(string path)
    {
        var folder = Path.Combine(_work, "old");
        Directory.CreateDirectory(folder);
        var old = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        File.Move(path, old);
        return old;
    }

    private string Staged(PackageFile file) => Package.At(Path.Combine(_work, "new"), file);

    private void ClearWork() => Try(() =>
    {
        if (Directory.Exists(_work))
            Directory.Delete(_work, recursive: true);
    });

    private void Report(SetupStep step, long done, long total, string? file = null) =>
        progress?.Report(new SetupProgress(step, total <= 0 ? 1 : (double)done / total, file));

    private static void DeleteFile(string path)
    {
        if (!File.Exists(path))
            return;
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
            File.SetAttributes(path, FileAttributes.Normal);
        File.Delete(path);
    }

    private static void RemoveEmptyFolders(string root, IEnumerable<PackageFile> files)
    {
        var folders = files.SelectMany(file => Parents(file.Path)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(folder => folder.Length).Select(folder => Path.Combine(root, folder)).Append(root);
        foreach (var folder in folders)
            Try(() =>
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
            });
    }

    private static IEnumerable<string> Parents(string path)
    {
        for (var index = path.LastIndexOf('/'); index > 0; index = path.LastIndexOf('/', index - 1))
            yield return path[..index].Replace('/', Path.DirectorySeparatorChar);
    }

    private static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Log.Error("Setup", error);
            return false;
        }
    }
}
