using NovaOS.Core.Layout;

namespace NovaOS.Core.Windowing;

public sealed record WindowInfo
{
    public required nint Handle { get; init; }
    public string Title { get; init; } = "";
    public string ClassName { get; init; } = "";
    public bool IsVisible { get; init; } = true;
    public bool IsCloaked { get; init; }
    public bool IsMinimized { get; init; }
    public bool HasOwner { get; init; }
    public bool IsToolWindow { get; init; }
    public bool IsAppWindow { get; init; }
    public bool CannotActivate { get; init; }
    public bool IsMaximized { get; init; }
    public bool CanResize { get; init; } = true;
    public string? ExePath { get; init; }
    public string? AppId { get; init; }
    public string? MonitorId { get; init; }

    // Minimiert: Lage vor dem Minimieren
    public PixelRect Bounds { get; init; }
}

public static class WindowRules
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame", "#32769",
    };

    // Fenster, die in eine Taskleiste gehören
    public static bool BelongsInDock(WindowInfo window) =>
        window.IsVisible && !window.IsCloaked && window.Title.Length > 0
        && !ShellClasses.Contains(window.ClassName)
        && (window.IsAppWindow || (!window.HasOwner && !window.IsToolWindow && !window.CannotActivate));

    public static bool IsFullscreen(PixelRect window, PixelRect monitor, string className) =>
        !ShellClasses.Contains(className) && window.Width > 0 && window.Covers(monitor);
}
