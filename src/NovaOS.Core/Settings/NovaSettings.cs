using NovaOS.Core.Performance;
using System.Text.Json.Serialization;
using NovaOS.Core.Appearance;
using NovaOS.Core.Apps;
using NovaOS.Core.Layout;
using NovaOS.Core.Mvvm;

namespace NovaOS.Core.Settings;

public enum NovaTheme { System, Dark, Light }
public enum LanguageMode { System, German, English }
public enum DockEdge { Bottom, Top, Left, Right }
public enum DockAlignment { Center, Start }
public enum IconSize { Small, Medium, Large }
public enum LauncherKey { CtrlAltSpace, CtrlSpace, AltSpace, None }
public enum OverviewKey { CtrlAltW, CtrlAltUp, None }
public enum DockKey { CtrlAltD, CtrlAltT, None }

// Apps gesetzt = Ordner im Startmenü
public sealed record PinnedApp(string Id, string Name, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<PinnedApp>? Apps = null)
{
    [JsonIgnore]
    public bool IsFolder => Apps is not null;
}

public sealed class NovaSettings
{
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;
    public bool FirstRun { get; set; } = true;
    public AppearanceSettings Appearance { get; set; } = new();
    public DesktopSettings Desktop { get; set; } = new();
    public DockSettings Dock { get; set; } = new();
    public LauncherSettings Launcher { get; set; } = new();
    public WindowSettings Windows { get; set; } = new();
    public NotificationSettings Notifications { get; set; } = new();
    public ExplorerSettings Explorer { get; set; } = new();
    public GamingSettings Gaming { get; set; } = new();
    public MonitorSettings Monitor { get; set; } = new();
    public BoostSettings Boost { get; set; } = new();
    public ModuleSettings Modules { get; set; } = new();

    [JsonIgnore]
    public IEnumerable<ObservableObject> Sections => [Appearance, Desktop, Dock, Launcher, Windows, Notifications, Explorer, Gaming, Monitor, Boost, Modules];

    // Ungültige Werte korrigieren
    public void Normalize()
    {
        Version = CurrentVersion;
        Appearance ??= new();
        Desktop ??= new();
        Dock ??= new();
        Launcher ??= new();
        Windows ??= new();
        Notifications ??= new();
        Explorer ??= new();
        Gaming ??= new();
        Monitor ??= new();
        Boost ??= new();
        Boost.Gaming = BoostPrograms.Clean(Boost.Gaming);
        Boost.Ai = BoostPrograms.Clean(Boost.Ai);
        Modules ??= new();
        Modules.Off = (Modules.Off ?? []).Where(module => !NovaModules.IsRequired(module) && module is not (NovaModule.Desktop or NovaModule.Dock)).Distinct().ToList();
        Gaming.Plan = Guid.TryParse(Gaming.Plan, out var plan) ? plan.ToString() : "";
        Explorer.Favorites = (Explorer.Favorites ?? []).Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        Appearance.Transparency = Math.Clamp(Appearance.Transparency, 0, 100);
        if (Appearance.TextSize != 0)
            Appearance.TextSize = Math.Clamp(Appearance.TextSize, 100, AppearanceSettings.MaxTextSize);
        if (!NovaColor.TryParse(Appearance.Accent, out _))
            Appearance.Accent = AppearanceSettings.DefaultAccent;
        Dock.Size = Math.Clamp(Dock.Size, DockSettings.MinSize, DockSettings.MaxSize);
        Dock.Pinned = PinBoard.Clean(Dock.Pinned, folders: false);
        Launcher.Pinned = PinBoard.Clean(Launcher.Pinned, folders: true);
        Launcher.Categories = Categories.Clean(Launcher.Categories);
        if (string.IsNullOrWhiteSpace(Desktop.Wallpaper))
            Desktop.Wallpaper = DesktopSettings.WallpaperAuto;
        Desktop.IconCells ??= [];
        Desktop.Wallpapers ??= [];
        Desktop.WidgetPlaces ??= [];
        Desktop.Notes = (Desktop.Notes ?? "") is { Length: > DesktopSettings.MaxNotes } notes ? notes[..DesktopSettings.MaxNotes] : Desktop.Notes ?? "";
        Windows.Gap = Math.Clamp(Windows.Gap, 0, WindowSettings.MaxGap);
        if (!NovaModules.IsUsable(NovaModules.Active(this)))
            Dock.Enabled = true;
    }
}

public sealed class AppearanceSettings : ObservableObject
{
    public const string DefaultAccent = "#8B5CF6";
    public const int MaxTextSize = 200;

    private NovaTheme _theme = NovaTheme.Dark;
    private string _accent = DefaultAccent;
    private int _transparency = 30;
    private int _textSize;
    private bool _animations = true;
    private LanguageMode _language = LanguageMode.System;

    public NovaTheme Theme { get => _theme; set => Set(ref _theme, value); }
    public string Accent { get => _accent; set => Set(ref _accent, value); }
    public int Transparency { get => _transparency; set => Set(ref _transparency, value); }
    // Prozent, 0 = wie Windows
    public int TextSize { get => _textSize; set => Set(ref _textSize, value); }
    public bool Animations { get => _animations; set => Set(ref _animations, value); }
    public LanguageMode Language { get => _language; set => Set(ref _language, value); }
}

public sealed class DesktopSettings : ObservableObject
{
    public const string WallpaperAuto = "nova";
    public const string WallpaperNight = "nova-night";
    public const string WallpaperDay = "nova-day";
    public const string WallpaperPlain = "plain";
    public const int MaxNotes = 4000;

    // Mitgelieferte Hintergründe
    public static readonly IReadOnlyList<string> BuiltInWallpapers =
        [WallpaperAuto, WallpaperNight, WallpaperDay, "aurora", "dusk", "graphite", WallpaperPlain];

    public static bool IsBuiltIn(string wallpaper) => BuiltInWallpapers.Contains(wallpaper, StringComparer.OrdinalIgnoreCase);

    private bool _enabled = true;
    private string _wallpaper = WallpaperAuto;
    private bool _showIcons = true;
    private bool _autoArrange = true;
    private IconSize _iconSize = IconSize.Medium;
    private bool _showClock = true;
    private bool _showStatus = true;
    private bool _showCalendar, _showNetwork, _showNotes;
    private string _notes = "";
    private Dictionary<string, string> _wallpapers = [];
    private Dictionary<string, WidgetPlace> _widgetPlaces = [];

    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public string Wallpaper { get => _wallpaper; set => Set(ref _wallpaper, value); }
    public bool ShowIcons { get => _showIcons; set => Set(ref _showIcons, value); }
    public bool AutoArrange { get => _autoArrange; set => Set(ref _autoArrange, value); }
    public IconSize IconSize { get => _iconSize; set => Set(ref _iconSize, value); }
    public bool ShowClock { get => _showClock; set => Set(ref _showClock, value); }
    public bool ShowStatus { get => _showStatus; set => Set(ref _showStatus, value); }
    public bool ShowCalendar { get => _showCalendar; set => Set(ref _showCalendar, value); }
    public bool ShowNetwork { get => _showNetwork; set => Set(ref _showNetwork, value); }
    public bool ShowNotes { get => _showNotes; set => Set(ref _showNotes, value); }
    public string Notes { get => _notes; set => Set(ref _notes, value); }
    public Dictionary<string, GridCell> IconCells { get; set; } = [];

    // Vom Benutzer verschobene Widgets
    public Dictionary<string, WidgetPlace> WidgetPlaces { get => _widgetPlaces; set => Set(ref _widgetPlaces, value); }

    // null = Standardplatz
    public void SetWidgetPlace(string widget, WidgetPlace? place)
    {
        var all = new Dictionary<string, WidgetPlace>(WidgetPlaces);
        if (place is { } value)
            all[widget] = value;
        else
            all.Remove(widget);
        WidgetPlaces = all;
    }

    // Abweichender Hintergrund je Bildschirm
    public Dictionary<string, string> Wallpapers { get => _wallpapers; set => Set(ref _wallpapers, value); }

    public string WallpaperFor(string monitor) => Wallpapers.GetValueOrDefault(monitor) is { Length: > 0 } own ? own : Wallpaper;

    // null = wie in den Einstellungen
    public void SetWallpaperFor(string monitor, string? wallpaper)
    {
        var all = new Dictionary<string, string>(Wallpapers);
        if (wallpaper is null)
            all.Remove(monitor);
        else
            all[monitor] = wallpaper;
        Wallpapers = all;
    }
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
    private bool _ownWindowsOnly;
    private List<PinnedApp> _pinned = [];

    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public DockEdge Edge { get => _edge; set => Set(ref _edge, value); }
    public DockAlignment Alignment { get => _alignment; set => Set(ref _alignment, value); }
    public int Size { get => _size; set => Set(ref _size, value); }
    public bool AutoHide { get => _autoHide; set => Set(ref _autoHide, value); }
    public bool ReserveSpace { get => _reserveSpace; set => Set(ref _reserveSpace, value); }
    public bool AllMonitors { get => _allMonitors; set => Set(ref _allMonitors, value); }
    public bool ShowSeconds { get => _showSeconds; set => Set(ref _showSeconds, value); }
    public bool OwnWindowsOnly { get => _ownWindowsOnly; set => Set(ref _ownWindowsOnly, value); }
    public List<PinnedApp> Pinned { get => _pinned; set => Set(ref _pinned, value); }
}

public sealed class LauncherSettings : ObservableObject
{
    private bool _showRecent = true;
    private bool _searchFiles = true;
    private LauncherKey _key = LauncherKey.CtrlAltSpace;
    private List<PinnedApp> _pinned = [];
    private List<AppCategory> _categories = [];

    public bool ShowRecent { get => _showRecent; set => Set(ref _showRecent, value); }
    public bool SearchFiles { get => _searchFiles; set => Set(ref _searchFiles, value); }
    public LauncherKey Key { get => _key; set => Set(ref _key, value); }
    public List<PinnedApp> Pinned { get => _pinned; set => Set(ref _pinned, value); }
    public List<AppCategory> Categories { get => _categories; set => Set(ref _categories, value); }
}

public sealed class WindowSettings : ObservableObject
{
    public const int MaxGap = 24;

    private bool _previews = true;
    private bool _overviewButton = true;
    private bool _desktopButton = true;
    private OverviewKey _overviewKey = OverviewKey.CtrlAltW;
    private DockKey _dockKey = DockKey.CtrlAltD;
    private int _gap = 8;

    public bool Previews { get => _previews; set => Set(ref _previews, value); }
    public bool OverviewButton { get => _overviewButton; set => Set(ref _overviewButton, value); }
    public bool DesktopButton { get => _desktopButton; set => Set(ref _desktopButton, value); }
    public OverviewKey OverviewKey { get => _overviewKey; set => Set(ref _overviewKey, value); }
    public DockKey DockKey { get => _dockKey; set => Set(ref _dockKey, value); }
    public int Gap { get => _gap; set => Set(ref _gap, value); }
}

public sealed class NotificationSettings : ObservableObject
{
    private bool _enabled;
    private bool _showContent = true;

    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public bool ShowContent { get => _showContent; set => Set(ref _showContent, value); }
}

// Plan leer = Energiesparplan nicht ändern
public sealed class GamingSettings : ObservableObject
{
    private bool _detect = true, _autoMode = true, _quiet = true, _stayAwake = true;
    private string _plan = "";

    public bool Detect { get => _detect; set => Set(ref _detect, value); }
    public bool AutoMode { get => _autoMode; set => Set(ref _autoMode, value); }
    public bool Quiet { get => _quiet; set => Set(ref _quiet, value); }
    public bool StayAwake { get => _stayAwake; set => Set(ref _stayAwake, value); }
    public string Plan { get => _plan; set => Set(ref _plan, value); }
}

public sealed class MonitorSettings : ObservableObject
{
    private bool _countUsage;

    public bool CountUsage { get => _countUsage; set => Set(ref _countUsage, value); }
}

public sealed class BoostSettings : ObservableObject
{
    private List<string> _gaming = [], _ai = [];
    private bool _reopen = true, _economy = true, _endHidden;

    public List<string> Gaming { get => _gaming; set => Set(ref _gaming, value); }
    public List<string> Ai { get => _ai; set => Set(ref _ai, value); }
    public bool Reopen { get => _reopen; set => Set(ref _reopen, value); }
    public bool Economy { get => _economy; set => Set(ref _economy, value); }
    public bool EndHidden { get => _endHidden; set => Set(ref _endHidden, value); }
}

public sealed class ExplorerSettings : ObservableObject
{
    private bool _openFolders = true;
    private bool _showHidden, _tiles, _split;
    private bool _preview = true;
    private List<string> _favorites = [];

    public bool OpenFolders { get => _openFolders; set => Set(ref _openFolders, value); }
    public bool ShowHidden { get => _showHidden; set => Set(ref _showHidden, value); }
    public bool Tiles { get => _tiles; set => Set(ref _tiles, value); }
    public bool Split { get => _split; set => Set(ref _split, value); }
    public bool Preview { get => _preview; set => Set(ref _preview, value); }
    public List<string> Favorites { get => _favorites; set => Set(ref _favorites, value); }
}
