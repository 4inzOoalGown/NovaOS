using NovaOS.Core.Settings;
using NovaOS.Native.Shell;

namespace NovaOS.UI.Services;

// Gemeinsame Funktionen aller Bereiche
public interface INovaShell
{
    SettingsStore Settings { get; }
    AppService Apps { get; }
    WindowService Windows { get; }
    StatusService Status { get; }
    bool IsSafeMode { get; }
    bool HotKeyFailed { get; }

    void ToggleLauncher();
    void CloseLauncher();
    void OpenSettings(string? page = null);
    void Open(string target);
    void Power(PowerAction action);
    void Exit();
}
