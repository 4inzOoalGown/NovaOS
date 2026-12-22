using System.Runtime.InteropServices;
using NovaOS.Core.Layout;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Lage und Eigenschaften eigener Fenster
public static class WindowPlacement
{
    public const int WindowPosChanging = 0x46, MouseActivate = 0x21, NcActivate = 0x86;
    public const int DoNotActivate = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public nint Window, After;
        public int X, Y, Width, Height;
        public uint Flags;
    }

    public static void Move(nint window, PixelRect rect) =>
        User32.SetWindowPos(window, 0, rect.Left, rect.Top, rect.Width, rect.Height,
            User32.NoZOrder | User32.NoActivatePos | User32.NoOwnerZOrder);

    public static void SetTopmost(nint window, bool topmost) =>
        User32.SetWindowPos(window, topmost ? User32.Topmost : User32.NotTopmost, 0, 0, 0, 0,
            User32.NoMove | User32.NoSize | User32.NoActivatePos | User32.NoOwnerZOrder);

    public static void SendToBottom(nint window) =>
        User32.SetWindowPos(window, User32.Bottom, 0, 0, 0, 0,
            User32.NoMove | User32.NoSize | User32.NoActivatePos | User32.NoOwnerZOrder);

    // Für WM_WINDOWPOSCHANGING
    public static void KeepAtBottom(nint lParam)
    {
        var position = Marshal.PtrToStructure<WindowPos>(lParam);
        if ((position.Flags & User32.NoZOrder) != 0)
            return;
        position.After = User32.Bottom;
        Marshal.StructureToPtr(position, lParam, false);
    }

    // Nicht in Alt+Tab und Taskleiste zeigen
    public static void HideFromSwitcher(nint window, bool activatable)
    {
        var style = User32.GetWindowLongPtr(window, User32.StyleEx).ToInt64() & ~User32.AppWindow | User32.ToolWindow;
        if (!activatable)
            style |= User32.NoActivate;
        User32.SetWindowLongPtr(window, User32.StyleEx, (nint)style);
    }

    // Desktop zählt nicht als Vollbild
    public static void MarkNotFullscreen(nint window) => User32.SetProp(window, "NonRudeHWND", 1);

    public static PixelRect Bounds(nint window) =>
        User32.GetWindowRect(window, out var rect) ? rect.ToPixelRect() : default;
}
