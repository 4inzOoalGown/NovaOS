using System.Security;
using Microsoft.Win32;

namespace NovaOS.Native.Store;

// Hauptprogramm eines installierten Pakets
public static class InstalledPrograms
{
    private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";

    public static string? Program(IReadOnlyList<string> codes, string? folder)
    {
        foreach (var code in codes.Where(code => code.Length > 0 && !code.Contains('\\')))
            foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var key = root.OpenSubKey(Uninstall + code);
                    if (FromIcon(key?.GetValue("DisplayIcon") as string) is { } program)
                        return program;
                    folder ??= key?.GetValue("InstallLocation") as string;
                }
                catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException)
                {
                }
        return Single(folder);
    }

    public static string? FromIcon(string? icon)
    {
        var path = Environment.ExpandEnvironmentVariables(icon ?? "").Trim();
        if (path.LastIndexOf(',') is > 0 and var comma && int.TryParse(path[(comma + 1)..], out _))
            path = path[..comma];
        path = path.Trim().Trim('"');
        return path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(path) && File.Exists(path) ? path : null;
    }

    // Nur wenn es genau ein Programm im Ordner gibt
    private static string? Single(string? folder)
    {
        try
        {
            folder = folder?.Trim().Trim('"');
            return folder is { Length: > 3 } && Path.IsPathFullyQualified(folder) && Directory.Exists(folder)
                && Directory.EnumerateFiles(folder, "*.exe").Take(2).ToList() is [var only] ? only : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
