using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Restore;

// Löscht nur Dateien, die NovaOS selbst angelegt hat
public static class OwnFiles
{
    private static readonly string[] Endings = ["", ".bak", ".tmp", ".damaged", ".reset", ".old", ".neu", ".neu.bak"];

    // false = etwas ist übrig geblieben
    public static bool Delete(NovaPaths paths)
    {
        var complete = true;
        string[] files = [paths.Settings, paths.History, paths.Session, paths.Changes, paths.Startup, paths.Games, paths.Store, paths.GamingChanges, paths.Usage, paths.Journal, paths.Log, paths.Check];
        foreach (var file in files.SelectMany(file => Endings.Select(ending => file + ending)))
            Try(() => File.Delete(file));
        foreach (var snapshot in new SnapshotStore(paths.Snapshots).List())
            Try(() => File.Delete(snapshot.Path));
        if (Directory.Exists(paths.Designs))
            Try(() =>
            {
                foreach (var file in Directory.EnumerateFiles(paths.Designs, "*.json"))
                    File.Delete(file);
            });
        foreach (var folder in new[] { paths.Snapshots, paths.Designs, paths.ParkedStartup, Path.GetDirectoryName(paths.Log)!, paths.Root })
            Try(() =>
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
            });
        return complete && !Directory.Exists(paths.Root);

        void Try(Action action)
        {
            try
            {
                action();
            }
            catch (DirectoryNotFoundException)
            {
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                complete = false;
            }
        }
    }
}
