using System.IO;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Setup;
using NovaOS.Native.Setup;
using NovaOS.UI.Controls;

namespace NovaOS.UI.Services;

// Umkehrbare Änderungen an Windows
public sealed class SystemService
{
    public SystemService(IValueStore store, NovaPaths paths)
    {
        Journal = new ChangeJournal(paths.Journal);
        Changes = new WindowsChanges(store, paths.Changes, Journal);
        Startup = new StartupSwitch(store, paths.Startup, Environment.GetFolderPath(Environment.SpecialFolder.Startup), paths.ParkedStartup, Journal);
    }

    public ChangeJournal Journal { get; }
    public WindowsChanges Changes { get; }
    public StartupSwitch Startup { get; }
    public string Program { get; } = Environment.ProcessPath ?? "";

    // Setup dieser Installation, null = NovaOS läuft aus einem entpackten Ordner
    public string? Setup => Path.GetDirectoryName(Program) is { } folder && InstalledNova.IsAt(new InstalledNova().Read(), folder)
        && Path.Combine(folder, Package.Setup) is var setup && File.Exists(setup) ? setup : null;

    // Alles, was NovaOS an Windows geändert hat. Kept = von anderer Seite geändert
    public (bool Complete, int Kept) UndoAll()
    {
        var kept = 0;
        var complete = Try(() => kept = Changes.RestoreAll().Kept);
        complete &= Try(() => kept += Startup.EnableAll().Kept);
        return (complete, kept);
    }

    // false = nicht gelungen oder abgelehnt, der Benutzer wurde informiert
    public bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Log.Error("Änderung an Windows fehlgeschlagen", error);
            NovaDialog.Inform(Texts.Get("backup.failed"), error.Message);
            return false;
        }
    }
}
