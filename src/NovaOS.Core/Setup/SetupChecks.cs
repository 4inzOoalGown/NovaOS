using NovaOS.Core.Updates;

namespace NovaOS.Core.Setup;

public enum CheckLevel { Good, Hint, Problem }

public sealed record SetupCheck(string Name, CheckLevel Level, string Text, params object[] Values);

public sealed record SetupFacts(int WindowsBuild, bool IsX64, bool IsElevated, long FreeBytes, long NeededBytes, string? Installed, string Version, bool PackageIsComplete);

public enum FolderProblem { None, Invalid, Protected, Occupied, Overlaps }

// Prüfungen vor der Installation
public static class SetupChecks
{
    public const int MinimumBuild = 19041, Windows11Build = 22000;
    private const long Reserve = 100L << 20;

    public static IReadOnlyList<SetupCheck> Run(SetupFacts facts) =>
    [
        facts.WindowsBuild < MinimumBuild ? new("windows", CheckLevel.Problem, "setup.check.windows.old", facts.WindowsBuild)
            : facts.WindowsBuild < Windows11Build ? new("windows", CheckLevel.Hint, "setup.check.windows.ten", facts.WindowsBuild)
            : new("windows", CheckLevel.Good, "setup.check.windows.good", facts.WindowsBuild),
        facts.IsX64 ? new("processor", CheckLevel.Good, "setup.check.processor.good") : new("processor", CheckLevel.Hint, "setup.check.processor.other"),
        facts.FreeBytes < facts.NeededBytes + Reserve ? new("space", CheckLevel.Problem, "setup.check.space.low", facts.NeededBytes + Reserve, facts.FreeBytes)
            : new("space", CheckLevel.Good, "setup.check.space.good", facts.NeededBytes, facts.FreeBytes),
        facts.PackageIsComplete ? new("package", CheckLevel.Good, "setup.check.package.good") : new("package", CheckLevel.Problem, "setup.check.package.bad"),
        .. facts.IsElevated ? new SetupCheck[] { new("rights", CheckLevel.Hint, "setup.check.rights.admin") } : [],
        .. facts.Installed is { } installed && NovaReleases.IsNewer(installed, facts.Version) ? new SetupCheck[] { new("version", CheckLevel.Hint, "setup.check.version.older", installed, facts.Version) } : [],
    ];

    // blocked = Ordner, die NovaOS nicht enthalten dürfen
    public static FolderProblem CheckFolder(string? folder, IEnumerable<string> blocked, IEnumerable<string> apart)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal) || folder.Contains('"') || folder.Contains('%'))
            return FolderProblem.Invalid;
        string full;
        try
        {
            full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return FolderProblem.Invalid;
        }
        if (Path.GetPathRoot(full) is { } root && Path.TrimEndingDirectorySeparator(root) == Path.TrimEndingDirectorySeparator(full))
            return FolderProblem.Protected;
        if (blocked.Any(other => IsInside(full, other)))
            return FolderProblem.Protected;
        if (apart.Any(other => IsInside(full, other) || IsInside(other, full)))
            return FolderProblem.Overlaps;
        if (File.Exists(full))
            return FolderProblem.Occupied;
        try
        {
            if (Directory.Exists(full) && Package.Read(full) is null && Directory.EnumerateFileSystemEntries(full).Any(entry => Path.GetFileName(entry) != PackageInstaller.WorkFolder))
                return FolderProblem.Occupied;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return FolderProblem.Protected;
        }
        return FolderProblem.None;
    }

    private static bool IsInside(string path, string folder)
    {
        if (string.IsNullOrEmpty(folder))
            return false;
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var child = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        return child.Equals(parent, StringComparison.OrdinalIgnoreCase) || child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
