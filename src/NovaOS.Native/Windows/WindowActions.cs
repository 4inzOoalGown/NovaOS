using NovaOS.Core.Layout;
using NovaOS.Core.Windowing;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

public static class WindowActions
{
    private const int Minimize = 6, Restore = 9;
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

    public static bool IsMinimized(nint window) => User32.IsIconic(window);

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
