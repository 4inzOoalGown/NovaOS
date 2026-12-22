using System.Globalization;
using Microsoft.Win32;
using NovaOS.Core.Setup;

namespace NovaOS.Native.Setup;

public sealed record Installation(string Folder, string Version);

// Eintrag unter „Installierte Apps“
public sealed class InstalledNova(string name = "NovaOS")
{
    private const string Parent = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    private string Key => $@"{Parent}\{name}";

    // null = nicht installiert
    public Installation? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue("InstallLocation") is string { Length: > 0 } folder && Directory.Exists(folder)
            ? new Installation(folder, key.GetValue("DisplayVersion") as string ?? "") : null;
    }

    public void Write(string folder, Package package)
    {
        var setup = $"\"{Path.Combine(folder, Package.Setup)}\"";
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        foreach (var (entry, text) in new[]
        {
            ("DisplayName", "NovaOS"), ("DisplayVersion", package.Version), ("Publisher", "NovaOS"), ("InstallLocation", folder),
            ("DisplayIcon", Path.Combine(folder, Package.Program)), ("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)),
            ("ModifyPath", setup), ("UninstallString", $"{setup} {SetupOptions.UninstallName}"),
            ("QuietUninstallString", $"{setup} {SetupOptions.UninstallName} {SetupOptions.QuietName}"),
        })
            key.SetValue(entry, text, RegistryValueKind.String);
        key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, package.Size / 1024), RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    public void Delete() => Registry.CurrentUser.DeleteSubKeyTree(Key, throwOnMissingSubKey: false);

    public static bool IsAt(Installation? installation, string? folder) =>
        installation is not null && folder is not null && Same(installation.Folder, folder);

    public static bool Same(string one, string two) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(one))
        .Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(two)), StringComparison.OrdinalIgnoreCase);
}
