using System.Runtime.InteropServices;
using System.Text;
using NovaOS.Core.Layout;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct Rect
{
    public int Left, Top, Right, Bottom;

    public Rect(PixelRect rect) => (Left, Top, Right, Bottom) = rect;

    public readonly PixelRect ToPixelRect() => new(Left, Top, Right, Bottom);
}

[StructLayout(LayoutKind.Sequential)]
internal struct Point
{
    public int X, Y;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct MonitorInfoEx
{
    public int Size;
    public Rect Monitor, Work;
    public uint Flags;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    public string Device;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DisplayDevice
{
    public int Size;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    public string Name;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string Description;
    public uint Flags;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string Id;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string Key;
}

[StructLayout(LayoutKind.Sequential)]
internal struct WindowPlacementData
{
    public int Length, Flags, ShowCommand;
    public Point Min, Max;
    public Rect Normal;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PixelSize
{
    public int Width, Height;
}

// dwmapi.h packt auf ein Byte
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct ThumbnailProperties
{
    public uint Flags;
    public Rect Destination, Source;
    public byte Opacity;
    public int Visible, ClientAreaOnly;
}

// INPUT für Tastatureingaben
[StructLayout(LayoutKind.Explicit, Size = 40)]
internal struct KeyInput
{
    [FieldOffset(0)] public uint Type;
    [FieldOffset(8)] public ushort Key;
    [FieldOffset(10)] public ushort Scan;
    [FieldOffset(12)] public uint Flags;
    [FieldOffset(16)] public uint Time;
    [FieldOffset(24)] public nint Extra;
}

[StructLayout(LayoutKind.Sequential)]
internal struct LastInput
{
    public uint Length, Time;
}

internal static class User32
{
    private const string Dll = "user32.dll";

    public const int StyleEx = -20, Style = -16;
    public const long ThickFrame = 0x40000;
    public const long ToolWindow = 0x80, AppWindow = 0x40000, NoActivate = 0x08000000;
    public const uint NoSize = 0x1, NoMove = 0x2, NoZOrder = 0x4, NoActivatePos = 0x10, FrameChanged = 0x20, NoOwnerZOrder = 0x200;
    public static readonly nint Topmost = -1, NotTopmost = -2, Bottom = 1;

    public delegate bool EnumWindowsCallback(nint window, nint parameter);
    public delegate bool EnumMonitorsCallback(nint monitor, nint context, nint rect, nint parameter);
    public delegate void WinEventCallback(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time);

    [DllImport(Dll)] public static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);
    [DllImport(Dll)] public static extern bool IsWindow(nint window);
    [DllImport(Dll)] public static extern bool IsWindowVisible(nint window);
    [DllImport(Dll)] public static extern bool IsIconic(nint window);
    [DllImport(Dll)] public static extern bool IsZoomed(nint window);
    [DllImport(Dll)] public static extern bool IsHungAppWindow(nint window);
    [DllImport(Dll)] public static extern bool ShowWindow(nint window, int command);
    [DllImport(Dll)] public static extern nint GetAncestor(nint window, uint kind);
    [DllImport(Dll)] public static extern bool GetWindowPlacement(nint window, ref WindowPlacementData placement);
    [DllImport(Dll)] public static extern nint GetWindow(nint window, uint command);
    [DllImport(Dll)] public static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport(Dll)] public static extern nint GetForegroundWindow();
    [DllImport(Dll)] public static extern bool SetForegroundWindow(nint window);
    [DllImport(Dll)] public static extern bool ShowWindowAsync(nint window, int command);
    [DllImport(Dll)] public static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport(Dll)] public static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport(Dll)] public static extern bool GetCursorPos(out Point point);
    [DllImport(Dll)] public static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport(Dll)] public static extern bool DestroyIcon(nint icon);
    [DllImport(Dll)] public static extern bool LockWorkStation();
    [DllImport(Dll)] public static extern bool UnhookWinEvent(nint hook);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(nint window, StringBuilder text, int size);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLength(nint window);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern int GetClassName(nint window, StringBuilder text, int size);

    [DllImport(Dll, EntryPoint = "GetWindowLongPtrW")]
    public static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport(Dll, EntryPoint = "SetWindowLongPtrW")]
    public static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport(Dll, EntryPoint = "GetClassLongPtrW")]
    public static extern nint GetClassLongPtr(nint window, int index);

    [DllImport(Dll, SetLastError = true)]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport(Dll, EntryPoint = "SendMessageTimeoutW")]
    public static extern nint SendMessageTimeout(nint window, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);

    [DllImport(Dll, EntryPoint = "SendMessageW")]
    public static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [DllImport(Dll, EntryPoint = "PostMessageW")]
    public static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [DllImport(Dll, EntryPoint = "DefWindowProcW")]
    public static extern nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern bool SetProp(nint window, string name, nint value);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessage(string name);

    [DllImport(Dll)]
    public static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventCallback callback, uint process, uint thread, uint flags);

    [DllImport(Dll)]
    public static extern bool EnumDisplayMonitors(nint context, nint clip, EnumMonitorsCallback callback, nint parameter);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(nint monitor, ref MonitorInfoEx info);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice info, uint flags);

    [DllImport(Dll)]
    public static extern uint SendInput(uint count, [In] KeyInput[] inputs, int size);

    [DllImport(Dll, SetLastError = true)]
    public static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport(Dll)]
    public static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    public static extern int DwmGetWindowRect(nint window, int attribute, out Rect value, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);

    [DllImport("dwmapi.dll")]
    public static extern int DwmUnregisterThumbnail(nint thumbnail);

    [DllImport("dwmapi.dll")]
    public static extern int DwmUpdateThumbnailProperties(nint thumbnail, ref ThumbnailProperties properties);

    [DllImport("dwmapi.dll")]
    public static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out PixelSize size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmExtendFrameIntoClientArea(nint window, ref Rect margins);
}
