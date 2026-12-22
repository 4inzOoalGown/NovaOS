using NovaOS.Core.Appearance;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;

namespace NovaOS.UI.Services;

public enum NovaTool { Monitor, Explorer, Gaming, Store }

// Gemeinsame Funktionen aller Bereiche
public interface INovaShell
{
    SettingsStore Settings { get; }
    AppService Apps { get; }
    WindowService Windows { get; }
    StatusService Status { get; }
    NotificationService Notifications { get; }
    DesignStore Designs { get; }
    SystemService System { get; }
    GamingService Gaming { get; }
    StoreService Store { get; }
    bool IsSafeMode { get; }
    bool HotKeyFailed { get; }
    bool OverviewKeyFailed { get; }

    void ToggleLauncher();
    void ToggleOverview();
    void CloseLauncher();
    void OpenSettings(string? page = null);
    void OpenTool(NovaTool tool, string? argument = null);
    void Open(string target);
    void Power(PowerAction action);
    void Exit();
}
