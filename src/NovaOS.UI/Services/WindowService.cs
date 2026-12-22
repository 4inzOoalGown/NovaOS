using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Services;

// Hält die Liste der offenen Fenster aktuell und ordnet Fenster an
public sealed class WindowService : IDisposable
{
    private readonly WindowWatcher _watcher = new();
    private readonly SettingsStore _settings;
    private readonly DispatcherTimer _debounce, _moves, _fallback;
    private List<nint> _hidden = [], _stubborn = [];
    private bool _busy, _again;

    public WindowService(SettingsStore settings, Dispatcher dispatcher)
    {
        _settings = settings;
        _debounce = Timer(dispatcher, TimeSpan.FromMilliseconds(60));
        _moves = Timer(dispatcher, TimeSpan.FromMilliseconds(300));
        _watcher.Changed += _debounce.Start;
        _watcher.Moved += _moves.Start;
        _watcher.ForegroundChanged += UpdateActive;

        // Fängt Änderungen ab, die Windows nicht meldet
        _fallback = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(_watcher.IsActive ? 10 : 2) };
        _fallback.Tick += (_, _) => Refresh();
        _fallback.Start();
        settings.Changed += OnSettingsChanged;
        OnSettingsChanged(null, null);
    }

    // Oberstes Fenster zuerst
    public IReadOnlyList<WindowInfo> Windows { get; private set; } = [];
    public nint Active { get; private set; }

    public event Action? Changed;
    public event Action? ActiveChanged;

    // Änderung von Windows abgelehnt
    public event Action? Refused;

    public async void Refresh()
    {
        if (_busy)
        {
            _again = true;
            return;
        }
        _busy = true;
        try
        {
            do
            {
                _again = false;
                Windows = await Task.Run(() => WindowList.Snapshot().Where(WindowRules.BelongsInDock).ToList());
            }
            while (_again);
            UpdateActive();
            Changed?.Invoke();
        }
        catch (Exception error)
        {
            Log.Error("Fensterliste nicht gelesen", error);
        }
        finally
        {
            _busy = false;
        }
    }

    public IEnumerable<WindowInfo> On(MonitorInfo monitor) =>
        Windows.Where(window => window.MonitorId == monitor.Id || (window.MonitorId is null && monitor.IsPrimary));

    public void Snap(nint window, SnapZone zone, MonitorInfo? monitor = null)
    {
        var gap = _settings.Current.Windows.Gap;
        Run(() => (monitor ?? Monitors.Of(window)) is { } target && WindowActions.Snap(window, zone, target, gap));
    }

    public void MoveTo(nint window, MonitorInfo monitor) => Run(() => WindowActions.MoveTo(window, monitor));

    // Standard: sichtbare Fenster des Bildschirms
    public void Tile(MonitorInfo monitor, IEnumerable<WindowInfo>? windows = null)
    {
        var gap = _settings.Current.Windows.Gap;
        var handles = (windows ?? On(monitor)).Where(window => !window.IsMinimized).Select(window => window.Handle).ToList();
        if (handles.Count > 0)
            Run(() => WindowActions.Tile(handles, monitor, gap));
    }

    // Alle Fenster minimieren oder zurückholen
    public void ToggleDesktop(Predicate<WindowInfo>? only = null)
    {
        var windows = Windows.Where(window => WindowActions.Exists(window.Handle) && only?.Invoke(window) != false)
            .Select(window => window with { IsMinimized = WindowActions.IsMinimized(window.Handle) })
            .ToList();
        if (ShowDesktop.ShouldRestore(windows, _hidden, _stubborn))
        {
            foreach (var window in ShowDesktop.ToRestore(windows, _hidden))
                WindowActions.RestoreWindow(window);
            _hidden = [];
        }
        else
        {
            var results = ShowDesktop.ToMinimize(windows).Select(window => (Window: window, Done: WindowActions.MinimizeWindow(window))).ToList();
            _hidden = results.Where(result => result.Done).Select(result => result.Window).ToList();
            _stubborn = results.Where(result => !result.Done).Select(result => result.Window).ToList();
        }
        _debounce.Start();
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _debounce.Stop();
        _moves.Stop();
        _fallback.Stop();
        _watcher.Dispose();
    }

    private DispatcherTimer Timer(Dispatcher dispatcher, TimeSpan interval)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = interval };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Refresh();
        };
        return timer;
    }

    private async void Run(Func<bool> action)
    {
        var done = false;
        try
        {
            done = await Task.Run(action);
        }
        catch (Exception error)
        {
            Log.Error("Fenster nicht angeordnet", error);
        }
        if (!done)
            Refused?.Invoke();
        Refresh();
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null or DockSettings)
            _watcher.TracksMoves = _settings.Current.Dock is { OwnWindowsOnly: true, AllMonitors: true };
    }

    // Dock und Startmenü ändern das aktive Fenster nicht
    private void UpdateActive()
    {
        var foreground = WindowActions.Foreground;
        if (foreground != Active && !WindowActions.IsOwnToolWindow(foreground))
            Active = foreground;
        ActiveChanged?.Invoke();
    }
}
