using System.IO;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.UI.Controls;

namespace NovaOS.UI.Services;

// Umkehrbare Änderungen an Windows
public sealed class SystemService(IValueStore store, NovaPaths paths)
{
    public WindowsChanges Changes { get; } = new(store, paths.Changes);
    public StartupSwitch Startup { get; } = new(store, paths.Startup, Environment.GetFolderPath(Environment.SpecialFolder.Startup), paths.ParkedStartup);
    public string Program { get; } = Environment.ProcessPath ?? "";

    // false = nicht gelungen, der Benutzer wurde informiert
    public bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Log.Error("Änderung an Windows fehlgeschlagen", error);
            NovaDialog.Inform(Texts.Get("backup.failed"), error.Message);
            return false;
        }
    }
}
