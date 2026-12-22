using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Services;

// Hält die Liste der offenen Fenster aktuell
public sealed class WindowService : IDisposable
{
    private readonly WindowWatcher _watcher = new();
    private readonly DispatcherTimer _debounce;
    private readonly DispatcherTimer _fallback;
    private bool _busy, _again;

    public WindowService(Dispatcher dispatcher)
    {
        _debounce = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(60) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Refresh();
        };
        _watcher.Changed += _debounce.Start;
        _watcher.ForegroundChanged += UpdateActive;

        // Fängt Änderungen ab, die Windows nicht meldet
        _fallback = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(_watcher.IsActive ? 10 : 2) };
        _fallback.Tick += (_, _) => Refresh();
        _fallback.Start();
    }

    public IReadOnlyList<WindowInfo> Windows { get; private set; } = [];
    public nint Active { get; private set; }

    public event Action? Changed;
    public event Action? ActiveChanged;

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

    public void Dispose()
    {
        _debounce.Stop();
        _fallback.Stop();
        _watcher.Dispose();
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
