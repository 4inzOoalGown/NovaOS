using NovaOS.Core.Layout;
using NovaOS.Core.Windowing;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

public static class WindowActions
{
    private const int Normal = 1, Maximized = 3, Minimize = 6, Restore = 9, FrameBounds = 9;
    private const uint SysCommand = 0x112;
    private const nint CloseCommand = 0xF060;

    public static nint Foreground => User32.GetForegroundWindow();

    public static void Activate(nint window)
    {
        if (User32.IsIconic(window))
            User32.ShowWindowAsync(window, Restore);
        User32.SetForegroundWindow(window);
    }

    public static void MinimizeWindow(nint window) => User32.ShowWindowAsync(window, Minimize);

    public static void Close(nint window) => User32.PostMessage(window, SysCommand, CloseCommand, 0);

    public static void RestoreWindow(nint window) => User32.ShowWindowAsync(window, Restore);

    public static bool IsMinimized(nint window) => User32.IsIconic(window);

    public static bool IsMaximized(nint window) => User32.IsZoomed(window);

    public static bool CanResize(nint window) => (User32.GetWindowLongPtr(window, User32.Style).ToInt64() & User32.ThickFrame) != 0;

    // Sichtbarer Rahmen ohne die unsichtbaren Ränder zum Ziehen
    public static PixelRect? FrameOf(nint window) =>
        User32.DwmGetWindowRect(window, FrameBounds, out var rect, 16) == 0 && !rect.ToPixelRect().IsEmpty ? rect.ToPixelRect() : null;

    // Wartet auf das fremde Programm, deshalb nicht im Oberflächen-Thread aufrufen.
    // false = Windows hat es abgelehnt, etwa bei Programmen mit Administratorrechten
    public static bool Snap(nint window, SnapZone zone, MonitorInfo monitor, int gap)
    {
        if (!CanMove(window))
            return false;
        if (zone == SnapZone.Maximize)
        {
            if (Monitors.Of(window)?.Id != monitor.Id && !Place(window, SnapLayout.Place(monitor.WorkArea, SnapZone.Center, 0), monitor.WorkArea))
                return false;
            User32.ShowWindow(window, Maximized);
            User32.SetForegroundWindow(window);
            return User32.IsZoomed(window);
        }
        if (!Place(window, SnapLayout.Place(monitor.WorkArea, zone, DockLayout.Scale(gap, monitor.Scale)), monitor.WorkArea))
            return false;
        User32.SetForegroundWindow(window);
        return true;
    }

    // Fenster eines Bildschirms nebeneinander
    public static bool Tile(IReadOnlyList<nint> windows, MonitorInfo monitor, int gap)
    {
        var movable = windows.Where(CanMove).ToList();
        var tiles = SnapLayout.Tile(monitor.WorkArea, movable.Count, DockLayout.Scale(gap, monitor.Scale));
        var done = movable.Count == windows.Count;
        for (var index = 0; index < movable.Count; index++)
            done &= Place(movable[index], tiles[index], monitor.WorkArea);
        return done;
    }

    public static bool MoveTo(nint window, MonitorInfo target)
    {
        if (!CanMove(window) || Monitors.Of(window) is not { } source)
            return false;
        if (source.Id == target.Id)
            return true;
        var maximized = User32.IsZoomed(window);
        if (User32.IsIconic(window) || maximized)
            User32.ShowWindow(window, Normal);
        if (!User32.GetWindowRect(window, out var rect))
            return false;
        var frame = FrameOf(window) ?? rect.ToPixelRect();
        var done = Place(window, SnapLayout.Transfer(frame, source.WorkArea, target.WorkArea, target.Scale / source.Scale), target.WorkArea);
        if (done && maximized)
            User32.ShowWindow(window, Maximized);
        User32.SetForegroundWindow(window);
        return done;
    }

    private static bool CanMove(nint window) => User32.IsWindow(window) && !User32.IsHungAppWindow(window);

    // Zweimal, weil ein Wechsel der Skalierung die Größe verändert
    private static bool Place(nint window, PixelRect target, PixelRect area)
    {
        const uint flags = User32.NoZOrder | User32.NoActivatePos | User32.NoOwnerZOrder;
        if (User32.IsIconic(window) || User32.IsZoomed(window))
            User32.ShowWindow(window, Normal);
        var resizable = CanResize(window);
        for (var pass = 0; pass < 2; pass++)
        {
            if (!User32.GetWindowRect(window, out var rect))
                return false;
            var bounds = rect.ToPixelRect();
            var frame = FrameOf(window) ?? bounds;
            var wanted = SnapLayout.Compensate(resizable ? target : SnapLayout.Center(target, frame.Width, frame.Height, area), bounds, frame);
            if (!User32.SetWindowPos(window, 0, wanted.Left, wanted.Top, wanted.Width, wanted.Height, resizable ? flags : flags | User32.NoSize))
                return false;
        }
        // Eine Mindestgröße kann über den Rand ragen
        if (FrameOf(window) is { } shown && SnapLayout.KeepInside(shown, area) is var inside && inside != shown && User32.GetWindowRect(window, out var now))
            User32.SetWindowPos(window, 0, now.Left + inside.Left - shown.Left, now.Top + inside.Top - shown.Top, 0, 0, flags | User32.NoSize);
        return true;
    }

    public static bool IsOwnToolWindow(nint window)
    {
        User32.GetWindowThreadProcessId(window, out var process);
        return process == Environment.ProcessId
            && (User32.GetWindowLongPtr(window, User32.StyleEx).ToInt64() & User32.ToolWindow) != 0;
    }

    // Vollbildprogramm im Vordergrund
    public static bool IsFullscreenOn(MonitorInfo monitor)
    {
        var window = Foreground;
        if (window == 0 || !User32.GetWindowRect(window, out var rect))
            return false;
        User32.GetWindowThreadProcessId(window, out var process);
        return process != Environment.ProcessId
            && WindowRules.IsFullscreen(rect.ToPixelRect(), monitor.Bounds, WindowList.ClassOf(window));
    }

    public static (int X, int Y) Cursor() => User32.GetCursorPos(out var point) ? (point.X, point.Y) : (0, 0);
}
