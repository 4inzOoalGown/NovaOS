using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Appearance;
using NovaOS.Core.Apps;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Notifications;
using NovaOS.Core.Performance;
using NovaOS.Core.Restore;
using NovaOS.Core.Settings;
using NovaOS.Core.Setup;
using NovaOS.Core.Store;
using NovaOS.Core.Updates;
using NovaOS.Core.Windowing;
using NovaOS.Dock;
using NovaOS.Explorer;
using NovaOS.Gaming;
using NovaOS.Launcher;
using NovaOS.Monitor;
using NovaOS.Native.Changes;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;
using NovaOS.Overview;
using NovaOS.Settings;
using NovaOS.Store;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;
using NovaOS.Update;

namespace NovaOS.Desktop;

// Verbindet Desktop, Dock, Startmenü und Einstellungen
public sealed class NovaShell : INovaShell, IDisposable
{
    private const int LauncherKeyId = 0x4E4F, OverviewKeyId = 0x4E50, DockKeyId = 0x4E51;
    private static readonly CultureInfo SystemLanguage = CultureInfo.CurrentUICulture;

    private readonly Dispatcher _dispatcher;
    private readonly SystemMessages _messages;
    private readonly List<DockWindow> _docks = [];
    private readonly List<DesktopWindow> _desktops = [];
    private readonly OverviewService _overview;
    private readonly Dictionary<NovaTool, Window> _tools = [];
    private DesktopFiles? _files;
    private LauncherWindow? _launcher;
    private SettingsWindow? _settingsWindow;
    private bool _started, _exiting, _refusalShown, _locked;

    public NovaShell(NovaPaths paths, bool safeMode, Dispatcher dispatcher, INotificationSource? notifications = null, IValueStore? values = null, TimeSpan? gameInterval = null, IPackageSource? packages = null, IUpdateSource? updates = null, HttpMessageHandler? web = null)
    {
        _dispatcher = dispatcher;
        IsSafeMode = safeMode;
        Settings = new SettingsStore(paths.Settings, snapshots: new SnapshotStore(paths.Snapshots));
        Settings.Snapshots?.Save(Settings.Current, SnapshotReason.Daily, DateTime.Now);
        Designs = new DesignStore(paths.Designs);
        values ??= new WindowsValues();
        System = new SystemService(values, paths);
        Log.Info($"Einstellungen: {Settings.Origin}");
        ApplyLanguage();
        ThemeManager.Apply(Settings.Current.Appearance);
        if (safeMode)
            Motion.IsEnabled = false;

        Apps = new AppService(Settings, new LaunchHistory(paths.History), dispatcher);
        Windows = new WindowService(Settings, dispatcher);
        Windows.Refused += OnRefused;
        Status = new StatusService(Settings, dispatcher);
        Notifications = new NotificationService(Settings, notifications ?? new WindowsNotifications(), dispatcher);
        Gaming = new GamingService(Settings, Apps, values, paths, dispatcher, gameInterval, System.Journal);
        Gaming.Changed += PauseServices;
        Usage = new UsageService(Settings, paths, dispatcher);
        Boost = new BoostService(Settings, Gaming, Usage.Log);
        Boost.EconomyChanged += Economize;
        Store = new StoreService(Apps, paths, packages);
        Updates = new UpdateService(System, dispatcher, IsBusy, RestartWindows, updates, web);
        _overview = new OverviewService(this, dispatcher);
        _messages = new SystemMessages();
        _messages.HotKeyPressed += OnHotKey;
        _messages.ScreenChanged += UpdateScreens;
        _messages.SystemThemeChanged += () => ThemeManager.Apply(Settings.Current.Appearance);
        _messages.SessionLocked += locked =>
        {
            _locked = locked;
            Usage.Pause(locked);
            PauseServices();
        };
        Settings.Changed += OnSettingsChanged;
    }

    public SettingsStore Settings { get; }
    public AppService Apps { get; }
    public WindowService Windows { get; }
    public StatusService Status { get; }
    public NotificationService Notifications { get; }
    public DesignStore Designs { get; }
    public SystemService System { get; }
    public GamingService Gaming { get; }
    public UsageService Usage { get; }
    public BoostService Boost { get; }
    public StoreService Store { get; }
    public UpdateService Updates { get; }
    public bool IsSafeMode { get; }

    // Aufgaben nach dem Beenden
    public string? RestartArguments { get; private set; }
    public bool DeleteData { get; private set; }
    public bool HotKeyFailed { get; private set; }
    public bool OverviewKeyFailed { get; private set; }
    public bool DockKeyFailed { get; private set; }

    public async Task StartAsync(string? page)
    {
        RegisterHotKeys();
        _started = true;
        UpdateScreens();
        _ = _dispatcher.InvokeAsync(PrepareLauncher, DispatcherPriority.ApplicationIdle);
        Windows.Refresh();

        if (IsSafeMode)
            OpenSettings("backup");
        else if (page is not null)
            OpenSettings(page);

        await Apps.ReloadAsync(force: true);
        _ = _dispatcher.InvokeAsync(WatchLater, DispatcherPriority.ApplicationIdle);
        _ = Gaming.ReloadAsync();
        if (Settings.Current.FirstRun)
        {
            Apps.PinDefaults();
            Settings.Current.FirstRun = false;
            Settings.SaveSoon();
            if (!IsSafeMode)
                OpenWelcome();
        }
        Log.Info($"NovaOS bereit nach {(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms");
    }

    private void PrepareLauncher()
    {
        if (!_exiting)
            _launcher ??= new LauncherWindow(this);
    }

    private void WatchLater()
    {
        if (!_exiting)
            _messages.WatchTextSize();
    }

    public void OpenCheck() => Present(Application.Current.Windows.OfType<CheckWindow>().FirstOrDefault() ?? new CheckWindow());

    public void OpenWelcome()
    {
        if (Application.Current.Windows.OfType<WelcomeWindow>().FirstOrDefault() is { } open)
            Present(open);
        else
            Present(new WelcomeWindow(this));
    }

    // Setup beendet NovaOS selbst, sobald es nötig ist
    public void OpenSetup(bool uninstall)
    {
        if (System.Setup is { } setup && !ShellActions.Open(setup, arguments: uninstall ? SetupOptions.UninstallName : null))
            NovaDialog.Inform(Texts.Get("shell.openfailed"), setup);
    }

    public void ToggleLauncher()
    {
        if (!_started || _exiting)
            return;
        if (!IsOn(NovaModule.Launcher))
        {
            OpenSettings();
            return;
        }
        PrepareLauncher();
        _overview.Close();
        if (_launcher!.IsVisible)
        {
            _launcher.Hide();
            return;
        }
        if (MonitorUnderCursor() is not { } under)
            return;
        var dock = DockOn(under);
        var edge = Settings.Current.Dock.Edge;
        if (dock is not null)
            _launcher.Open(dock.Bounds, dock.Monitor, edge, dock.LauncherAnchor);
        else
            _launcher.Open(DockLayout.Strip(under.WorkArea, DockEdge.Bottom, 0, under.Scale), under, DockEdge.Bottom, (under.Bounds.Left + under.Bounds.Right) / 2);
        _ = Apps.ReloadAsync();
    }

    public void CloseLauncher() => _launcher?.Hide();

    private static MonitorInfo? MonitorUnderCursor()
    {
        var (x, y) = WindowActions.Cursor();
        var monitors = Monitors.All();
        return monitors.FirstOrDefault(monitor => monitor.Bounds.Contains(x, y)) ?? monitors.FirstOrDefault();
    }

    private DockWindow? DockOn(MonitorInfo monitor) => _docks.FirstOrDefault(window => window.Monitor.Id == monitor.Id) ?? _docks.FirstOrDefault();

    // Dock mit der Tastatur bedienen
    public void FocusDock()
    {
        CloseLauncher();
        _overview.Close();
        if (MonitorUnderCursor() is { } monitor)
            DockOn(monitor)?.ToggleKeys();
    }

    public void ToggleOverview()
    {
        CloseLauncher();
        _overview.Toggle();
    }

    public void OpenSettings(string? page = null)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.ShowPage(page);
        Present(_settingsWindow);
    }

    private bool IsOn(NovaModule module) => NovaModules.IsOn(Settings.Current, module);

    public void OpenTool(NovaTool tool, string? argument = null)
    {
        if (!IsOn(ModuleOf(tool)))
        {
            OpenSettings("modules");
            return;
        }
        switch (tool)
        {
            case NovaTool.Explorer:
                var explorer = Tool(tool, () => new ExplorerWindow(this));
                if (argument is not null || explorer.Tabs.Count == 0)
                    explorer.OpenTab(argument);
                break;
            case NovaTool.Gaming:
                Tool(tool, () => new GamingWindow(this)).ShowPage(argument);
                break;
            case NovaTool.Store:
                Tool(tool, () => new StoreWindow(this)).ShowPage(argument);
                break;
            case NovaTool.Update:
                Tool(tool, () => new UpdateWindow(this)).ShowPage(argument);
                break;
            default:
                Tool(tool, () => new MonitorWindow(this)).ShowPage(argument);
                break;
        }
        Present(_tools[tool]);
    }

    private static NovaModule ModuleOf(NovaTool tool) => Enum.Parse<NovaModule>(tool.ToString());

    private T Tool<T>(NovaTool tool, Func<T> create) where T : Window
    {
        if (_tools.TryGetValue(tool, out var open))
            return (T)open;
        var window = create();
        window.Closed += (_, _) => _tools.Remove(tool);
        _tools[tool] = window;
        return window;
    }

    private static void Present(Window window)
    {
        window.Show();
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Activate();
    }

    public void Open(string target)
    {
        if (Settings.Current.Explorer.OpenFolders && IsOn(NovaModule.Explorer) && Path.IsPathFullyQualified(target) && Directory.Exists(target))
        {
            OpenTool(NovaTool.Explorer, target);
            return;
        }
        if (!ShellActions.Open(target))
            NovaDialog.Inform(Texts.Get("shell.openfailed"), target);
    }

    public void Power(PowerAction action)
    {
        var key = $"power.{action.ToString().ToLowerInvariant()}";
        if (PowerActions.NeedsConfirmation(action) && !NovaDialog.Confirm(Texts.Get(key), Texts.Get("power.confirm"), Texts.Get(key)))
            return;
        Settings.Flush();
        if (!PowerActions.Run(action))
            NovaDialog.Inform(Texts.Get(key), Texts.Get("power.failed"));
    }

    public void Exit()
    {
        if (_exiting || (Store.Queue.IsBusy && !NovaDialog.Confirm(Texts.Get("store.exit"), Texts.Get("store.exit.info"), Texts.Get("store.exit.accept"))))
            return;
        _exiting = true;
        _dispatcher.BeginInvoke(() => Application.Current.Shutdown());
    }

    public void RestartNova(bool safe)
    {
        RestartArguments = safe ? StartOptions.SafeName : "";
        Exit();
        if (!_exiting)
            RestartArguments = null;
    }

    // Windows zurückstellen, dann beenden
    public void Remove(bool deleteData)
    {
        var (complete, kept) = System.UndoAll();
        if (!complete || !System.Try(() => System.Startup.SetNova(System.Program, false)))
            return;
        if (kept > 0)
            NovaDialog.Inform(Texts.Get("changes.title"), Texts.Format("changes.kept", kept));
        DeleteData = deleteData;
        Exit();
        if (!_exiting)
            DeleteData = false;
    }

    private bool IsBusy() => Gaming.Kind != BoostKind.None || Store.Queue.IsBusy || IsCovered();

    private bool IsCovered() => _docks.Count > 0 && _docks.All(other => other.IsFullscreenCovered);

    private void RestartWindows()
    {
        Settings.Flush();
        if (!PowerActions.Run(PowerAction.Restart))
            NovaDialog.Inform(Texts.Get("power.restart"), Texts.Get("power.failed"));
    }

    // Aufräumen und Speichern
    public void Dispose()
    {
        _exiting = true;
        Settings.Changed -= OnSettingsChanged;
        Try(_overview.Close);
        foreach (var dock in _docks)
            Try(dock.Close);
        foreach (var desktop in _desktops)
            Try(desktop.Close);
        Try(() => _launcher?.CloseForever());
        Try(() => _settingsWindow?.Close());
        foreach (var window in Application.Current.Windows.OfType<NovaWindow>().Where(window => window is WelcomeWindow or CheckWindow).ToArray())
            Try(window.Close);
        foreach (var tool in _tools.Values.ToArray())
            Try(tool.Close);
        Updates.Dispose();
        Try(Boost.Dispose);
        Try(Gaming.Dispose);
        Try(Usage.Dispose);
        _files?.Dispose();
        _messages.Dispose();
        Status.Dispose();
        Notifications.Dispose();
        Windows.Dispose();
        Apps.Dispose();
        Settings.Dispose();
    }

    // Fenster an die vorhandenen Bildschirme anpassen
    private void UpdateScreens()
    {
        if (_exiting || !_started)
            return;
        // Ohne Bildschirm alles behalten
        var monitors = Monitors.All();
        if (monitors.Count == 0)
            return;
        _overview.Close();
        var dock = Settings.Current.Dock;
        var docks = dock.Enabled ? monitors.Where(monitor => dock.AllMonitors || monitor.IsPrimary).ToList() : [];
        Match(_docks, docks, window => window.Monitor.Id, (window, monitor) => window.MoveToMonitor(monitor), monitor =>
        {
            var window = new DockWindow(this, monitor);
            window.Placed += PlaceDesktops;
            window.FullscreenChanged += PauseServices;
            return window;
        });

        var desktops = Settings.Current.Desktop.Enabled && !IsSafeMode ? monitors : [];
        if (desktops.Count > 0)
            _files ??= new DesktopFiles(Apps, _dispatcher);
        Match(_desktops, desktops, window => window.Monitor.Id, (_, _) => { },
            monitor => new DesktopWindow(this, monitor, monitor.IsPrimary ? _files : null));
        PlaceDesktops();
    }

    private void PauseServices()
    {
        var covered = IsCovered();
        Status.Pause(covered || _locked);
        Notifications.Pause(covered || _locked || (Gaming.IsModeOn && Settings.Current.Gaming.Quiet));
    }

    // Startmenü abbauen, es entsteht beim nächsten Öffnen neu
    private void Economize(bool on)
    {
        OwnProcess.SetEconomy(on);
        if (!on)
            return;
        if (_launcher is { IsVisible: false })
        {
            _launcher.CloseForever();
            _launcher = null;
        }
        _dispatcher.InvokeAsync(OwnProcess.FreeMemory, DispatcherPriority.ApplicationIdle);
    }

    // Symbole und Widgets weichen Taskleiste und Dock aus
    private void PlaceDesktops()
    {
        if (_desktops.Count == 0)
            return;
        var dock = Settings.Current.Dock;
        foreach (var monitor in Monitors.All())
        {
            var area = monitor.WorkArea;
            if (!dock.AutoHide && _docks.FirstOrDefault(window => window.Monitor.Id == monitor.Id) is { } window)
                area = DockLayout.Remaining(area, window.Bounds, dock.Edge);
            _desktops.FirstOrDefault(desktop => desktop.Monitor.Id == monitor.Id)?.MoveToMonitor(monitor, area);
        }
    }

    private static void Match<T>(List<T> windows, List<MonitorInfo> monitors, Func<T, string> idOf, Action<T, MonitorInfo> move, Func<MonitorInfo, T> create) where T : Window
    {
        foreach (var window in windows.Where(window => monitors.All(monitor => monitor.Id != idOf(window))).ToArray())
        {
            windows.Remove(window);
            window.Close();
        }
        foreach (var monitor in monitors)
        {
            if (windows.FirstOrDefault(window => idOf(window) == monitor.Id) is { } existing)
            {
                move(existing, monitor);
                continue;
            }
            var window = create(monitor);
            windows.Add(window);
            window.Show();
        }
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null or AppearanceSettings)
        {
            if (property is null or nameof(AppearanceSettings.Language))
                ApplyLanguage();
            ThemeManager.Apply(Settings.Current.Appearance);
        }
        if (section is null or ModuleSettings)
            CloseUnused();
        if (section is null || property is nameof(DockSettings.Enabled) or nameof(DockSettings.AllMonitors))
            UpdateScreens();
        if (section is null or ModuleSettings || property is nameof(LauncherSettings.Key) or nameof(WindowSettings.OverviewKey) or nameof(WindowSettings.DockKey) or nameof(DockSettings.Enabled))
            RegisterHotKeys();
    }

    private void CloseUnused()
    {
        if (!IsOn(NovaModule.Launcher))
            CloseLauncher();
        foreach (var tool in _tools.Where(tool => !IsOn(ModuleOf(tool.Key))).Select(tool => tool.Value).ToArray())
            tool.Close();
    }

    private void RegisterHotKeys()
    {
        HotKeyFailed = !_messages.Register(LauncherKeyId, KeyChord.Of(IsOn(NovaModule.Launcher) ? Settings.Current.Launcher.Key : LauncherKey.None));
        if (HotKeyFailed)
            Log.Error($"Tastenkombination belegt: {Settings.Current.Launcher.Key}");
        OverviewKeyFailed = !_messages.Register(OverviewKeyId, KeyChord.Of(Settings.Current.Windows.OverviewKey));
        if (OverviewKeyFailed)
            Log.Error($"Tastenkombination belegt: {Settings.Current.Windows.OverviewKey}");
        DockKeyFailed = !_messages.Register(DockKeyId, KeyChord.Of(Settings.Current.Dock.Enabled ? Settings.Current.Windows.DockKey : DockKey.None));
        if (DockKeyFailed)
            Log.Error($"Tastenkombination belegt: {Settings.Current.Windows.DockKey}");
    }

    private void OnHotKey(int id)
    {
        if (id == LauncherKeyId)
            ToggleLauncher();
        else if (id == OverviewKeyId)
            ToggleOverview();
        else if (id == DockKeyId)
            FocusDock();
    }

    private void OnRefused()
    {
        if (_refusalShown)
            return;
        _refusalShown = true;
        NovaDialog.Inform(Texts.Get("window.refused"), Texts.Get("window.refused.info"));
        _refusalShown = false;
    }

    private void ApplyLanguage()
    {
        Texts.Use(Settings.Current.Appearance.Language, SystemLanguage);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Texts.Culture;
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            Log.Error("Fehler beim Beenden", error);
        }
    }
}
