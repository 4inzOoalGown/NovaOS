using System.Windows.Threading;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Overview;

// Fensterübersicht, ein Fenster je Bildschirm
public sealed class OverviewService(INovaShell shell, Dispatcher dispatcher)
{
    private readonly List<OverviewWindow> _windows = [];

    public bool IsOpen => _windows.Count > 0;

    public void Toggle()
    {
        if (IsOpen)
            Close();
        else
            Open();
    }

    public void Close()
    {
        var windows = _windows.ToArray();
        _windows.Clear();
        foreach (var window in windows)
            window.CloseOnce();
    }

    private void Open()
    {
        foreach (var monitor in Monitors.All())
        {
            var window = new OverviewWindow(shell, monitor);
            window.Chosen += Choose;
            window.Dismissed += Close;
            window.FocusLost += OnFocusLost;
            _windows.Add(window);
            window.Open();
        }
        // Größen und Titel können seit der letzten Meldung veraltet sein
        shell.Windows.Refresh();
        var (x, y) = WindowActions.Cursor();
        (_windows.FirstOrDefault(window => window.Monitor.Bounds.Contains(x, y)) ?? _windows.FirstOrDefault())?.TakeFocus();
    }

    private void Choose(nint window)
    {
        Close();
        WindowActions.Activate(window);
    }

    // Der Wechsel zwischen den eigenen Fenstern schließt nichts
    private void OnFocusLost() => dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
    {
        if (IsOpen && !_windows.Any(window => window.IsActive))
            Close();
    });
}
