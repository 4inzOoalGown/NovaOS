using System.Diagnostics;
using System.IO;
using NovaOS.Core.Setup;

namespace NovaOS.Installer;

// Zum Entfernen läuft das Setup aus einer Kopie, weil Windows laufende Programme nicht löscht
public static class SelfCopy
{
    private const string Prefix = "NovaOS-Setup-";
    private static readonly int[] Pauses = [2, 4, 8, 16];

    public static void Start(string folder, Package package, SetupOptions options)
    {
        var copy = Path.Combine(Path.GetTempPath(), Prefix + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var file in package.Files)
            {
                var path = Package.At(copy, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(Package.At(folder, file), path);
            }
            var start = new ProcessStartInfo(Path.Combine(copy, Package.Setup)) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
            foreach (var argument in new[] { SetupOptions.UninstallName, SetupOptions.CopyName, $"{SetupOptions.FolderName}={folder}" })
                start.ArgumentList.Add(argument);
            if (options.Quiet)
                start.ArgumentList.Add(SetupOptions.QuietName);
            if (options.DeleteData)
                start.ArgumentList.Add(SetupOptions.DeleteDataName);
            using var process = Process.Start(start);
        }
        catch
        {
            if (Directory.Exists(copy))
                Directory.Delete(copy, recursive: true);
            throw;
        }
    }

    // Kopie nach dem Beenden löschen
    public static void DeleteLater()
    {
        var folder = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if (!Path.GetFileName(folder).StartsWith(Prefix, StringComparison.Ordinal) || folder.Contains('"') || folder.Contains('%'))
            return;
        var attempts = Pauses.Select(seconds => $"ping -n {seconds} 127.0.0.1 >nul & rd /s /q \"{folder}\" 2>nul");
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c {string.Join(" & ", attempts)}")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath(),
        });
    }
}
