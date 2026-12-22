using System.Text.Json.Serialization;
using NovaOS.Core.Appearance;
using NovaOS.Core.Layout;
using NovaOS.Core.Mvvm;

namespace NovaOS.Core.Settings;

public enum NovaTheme { System, Dark, Light }
public enum LanguageMode { System, German, English }
public enum DockEdge { Bottom, Top, Left, Right }
public enum DockAlignment { Center, Start }
public enum IconSize { Small, Medium, Large }
public enum LauncherKey { CtrlAltSpace, CtrlSpace, AltSpace, None }

public sealed record PinnedApp(string Id, string Name);

public sealed class NovaSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public bool FirstRun { get; set; } = true;
    public AppearanceSettings Appearance { get; set; } = new();
    public DesktopSettings Desktop { get; set; } = new();
    public DockSettings Dock { get; set; } = new();
    public LauncherSettings Launcher { get; set; } = new();

    [JsonIgnore]
    public IEnumerable<ObservableObject> Sections => [Appearance, Desktop, Dock, Launcher];

    // Ungültige Werte korrigieren
    public void Normalize()
    {
        Version = CurrentVersion;
        Appearance ??= new();
        Desktop ??= new();
        Dock ??= new();
        Launcher ??= new();

        Appearance.Transparency = Math.Clamp(Appearance.Transparency, 0, 100);
        if (!NovaColor.TryParse(Appearance.Accent, out _))
            Appearance.Accent = AppearanceSettings.DefaultAccent;
        Dock.Size = Math.Clamp(Dock.Size, DockSettings.MinSize, DockSettings.MaxSize);
        Dock.Pinned = Clean(Dock.Pinned);
        Launcher.Pinned = Clean(Launcher.Pinned);
        if (string.IsNullOrWhiteSpace(Desktop.Wallpaper))
            Desktop.Wallpaper = DesktopSettings.WallpaperAuto;
        Desktop.IconCells ??= [];
    }

    private static List<PinnedApp> Clean(List<PinnedApp>? apps) =>
        (apps ?? []).Where(app => !string.IsNullOrWhiteSpace(app?.Id) && !string.IsNullOrWhiteSpace(app.Name))
            .DistinctBy(app => app.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
}

public sealed class AppearanceSettings : ObservableObject
{
    public const string DefaultAccent = "#8B5CF6";

    private NovaTheme _theme = NovaTheme.Dark;
    private string _accent = DefaultAccent;
    private int _transparency = 30;
    private bool _animations = true;
    private LanguageMode _language = LanguageMode.System;

    public NovaTheme Theme { get => _theme; set => Set(ref _theme, value); }
    public string Accent { get => _accent; set => Set(ref _accent, value); }
    public int Transparency { get => _transparency; set => Set(ref _transparency, value); }
    public bool Animations { get => _animations; set => Set(ref _animations, value); }
    public LanguageMode Language { get => _language; set => Set(ref _language, value); }
}

public sealed class DesktopSettings : ObservableObject
{
    public const string WallpaperAuto = "nova";
    public const string WallpaperNight = "nova-night";
    public const string WallpaperDay = "nova-day";
    public const string WallpaperPlain = "plain";

    private bool _enabled = true;
    private string _wallpaper = WallpaperAuto;
    private bool _showIcons = true;
    private bool _autoArrange = true;
    private IconSize _iconSize = IconSize.Medium;
    private bool _showClock = true;
    private bool _showStatus = true;

    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public string Wallpaper { get => _wallpaper; set => Set(ref _wallpaper, value); }
    public bool ShowIcons { get => _showIcons; set => Set(ref _showIcons, value); }
    public bool AutoArrange { get => _autoArrange; set => Set(ref _autoArrange, value); }
    public IconSize IconSize { get => _iconSize; set => Set(ref _iconSize, value); }
    public bool ShowClock { get => _showClock; set => Set(ref _showClock, value); }
    public bool ShowStatus { get => _showStatus; set => Set(ref _showStatus, value); }
    public Dictionary<string, GridCell> IconCells { get; set; } = [];
}

public sealed class DockSettings : ObservableObject
{
    public const int MinSize = 44;
    public const int MaxSize = 80;

    private bool _enabled = true;
    private DockEdge _edge = DockEdge.Bottom;
    private DockAlignment _alignment = DockAlignment.Center;
    private int _size = 56;
    private bool _autoHide;
    private bool _reserveSpace = true;
    private bool _allMonitors;
    private bool _showSeconds;
    private List<PinnedApp> _pinned = [];

    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public DockEdge Edge { get => _edge; set => Set(ref _edge, value); }
    public DockAlignment Alignment { get => _alignment; set => Set(ref _alignment, value); }
    public int Size { get => _size; set => Set(ref _size, value); }
    public bool AutoHide { get => _autoHide; set => Set(ref _autoHide, value); }
    public bool ReserveSpace { get => _reserveSpace; set => Set(ref _reserveSpace, value); }
    public bool AllMonitors { get => _allMonitors; set => Set(ref _allMonitors, value); }
    public bool ShowSeconds { get => _showSeconds; set => Set(ref _showSeconds, value); }
    public List<PinnedApp> Pinned { get => _pinned; set => Set(ref _pinned, value); }
}

public sealed class LauncherSettings : ObservableObject
{
    private bool _showRecent = true;
    private LauncherKey _key = LauncherKey.CtrlAltSpace;
    private List<PinnedApp> _pinned = [];

    public bool ShowRecent { get => _showRecent; set => Set(ref _showRecent, value); }
    public LauncherKey Key { get => _key; set => Set(ref _key, value); }
    public List<PinnedApp> Pinned { get => _pinned; set => Set(ref _pinned, value); }
}
