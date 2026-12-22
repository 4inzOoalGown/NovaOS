using NovaOS.Core.Mvvm;
using NovaOS.Core.Settings;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Settings;

public sealed record PageLink(string Id, string Icon);

public sealed class SettingsViewModel : ObservableObject
{
    public static readonly IReadOnlyList<PageLink> Pages =
    [
        new("appearance", "palette"), new("desktop", "image"), new("dock", "dock"), new("windows", "overview"), new("launcher", "apps"), new("explorer", "folder"), new("notifications", "bell"),
        new("system", "cpu"), new("control", "external"), new("privacy", "shield"), new("energy", "charging"), new("clean", "trash"), new("modules", "tile"), new("backup", "backup"), new("about", "info"),
    ];

    public SettingsViewModel(INovaShell shell)
    {
        Shell = shell;
        shell.Settings.Changed += OnChanged;
        ThemeManager.Changed += OnTheme;
    }

    public INovaShell Shell { get; }
    public AppearanceSettings Appearance => Shell.Settings.Current.Appearance;
    public DesktopSettings Desktop => Shell.Settings.Current.Desktop;
    public DockSettings Dock => Shell.Settings.Current.Dock;
    public LauncherSettings Launcher => Shell.Settings.Current.Launcher;
    public WindowSettings Windows => Shell.Settings.Current.Windows;
    public ExplorerSettings Explorer => Shell.Settings.Current.Explorer;
    public NotificationSettings Notifications => Shell.Settings.Current.Notifications;
    public StatusService Status => Shell.Status;
    public bool IsSafeMode => Shell.IsSafeMode;
    public bool HotKeyFailed => Shell.HotKeyFailed;
    public bool OverviewKeyFailed => Shell.OverviewKeyFailed;
    public bool DockKeyFailed => Shell.DockKeyFailed;
    public bool HasBackdrop { get; } = Backdrop.IsSupported;

    // Windows gibt die Farben vor
    public bool IsContrast => ThemeManager.Current.IsContrast;

    public void Detach()
    {
        Shell.Settings.Changed -= OnChanged;
        ThemeManager.Changed -= OnTheme;
    }

    private void OnTheme() => Raise(nameof(IsContrast));

    private void OnChanged(object? section, string? property)
    {
        if (section is null)
            Raise("");
        else if (property == nameof(LauncherSettings.Key))
            Raise(nameof(HotKeyFailed));
        else if (property == nameof(WindowSettings.OverviewKey))
            Raise(nameof(OverviewKeyFailed));
        else if (property == nameof(WindowSettings.DockKey))
            Raise(nameof(DockKeyFailed));
    }
}
