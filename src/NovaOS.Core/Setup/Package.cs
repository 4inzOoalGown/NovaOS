using System.Security.Cryptography;
using System.Text.Json;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Setup;

public sealed record PackageFile(string Path, long Size, string Hash);

// Liste aller Programmdateien mit Prüfsummen
public sealed record Package(string Version, IReadOnlyList<PackageFile> Files)
{
    public const string FileName = "NovaOS.files.json", Program = "NovaOS.exe", Setup = "NovaOS-Setup.exe";

    public long Size => Files.Sum(file => file.Size);

    // null = keine oder ungültige Liste
    public static Package? Read(string folder)
    {
        var path = Path.Combine(folder, FileName);
        if (!JsonFile.TryRead<Package>(path, out var package) || package is not { Version.Length: > 0, Files.Count: > 0 })
            return null;
        return package.Files.All(IsValid) && package.Files.DistinctBy(file => file.Path, StringComparer.OrdinalIgnoreCase).Count() == package.Files.Count
            && package.Files.Any(file => file.Path == Program) ? package : null;
    }

    public static Package Create(string folder, string version) => new(version, Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .Select(path => (Path: path, Name: Path.GetRelativePath(folder, path).Replace('\\', '/')))
        .Where(file => file.Name != FileName)
        .OrderBy(file => file.Name, StringComparer.Ordinal)
        .Select(file => new PackageFile(file.Name, new FileInfo(file.Path).Length, HashOf(file.Path))).ToList());

    public void Write(string folder) => JsonFile.Write(Path.Combine(folder, FileName), this);

    // Fehlende oder veränderte Dateien
    public IReadOnlyList<PackageFile> Damaged(string folder, Action<long>? checkedBytes = null, CancellationToken token = default)
    {
        var damaged = new List<PackageFile>();
        foreach (var file in Files)
        {
            token.ThrowIfCancellationRequested();
            if (!Matches(folder, file))
                damaged.Add(file);
            checkedBytes?.Invoke(file.Size);
        }
        return damaged;
    }

    public static string At(string folder, PackageFile file) => Path.Combine(folder, file.Path.Replace('/', Path.DirectorySeparatorChar));

    public static bool Matches(string folder, PackageFile file)
    {
        var path = At(folder, file);
        try
        {
            return File.Exists(path) && new FileInfo(path).Length == file.Size && HashOf(path) == file.Hash;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string HashOf(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 20);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    // Nur Pfade innerhalb des Programmordners
    private static bool IsValid(PackageFile? file) =>
        file is { Path.Length: > 0, Size: >= 0, Hash.Length: 64 }
        && file.Path.All(letter => letter >= ' ' && !"\\:*?\"<>|".Contains(letter))
        && file.Path.Split('/').All(part => part.Length > 0 && part.Trim(' ', '.').Length > 0 && !part.EndsWith('.') && !part.EndsWith(' '))
        && !file.Path.Equals(FileName, StringComparison.OrdinalIgnoreCase)
        && !file.Path.StartsWith(PackageInstaller.WorkFolder + "/", StringComparison.OrdinalIgnoreCase);
}
