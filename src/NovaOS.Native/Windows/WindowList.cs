using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using NovaOS.Core.Windowing;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Offene Fenster anderer Programme, nur lesend
public static class WindowList
{
    private static readonly ConcurrentDictionary<uint, (string? Path, string? AppId)> Processes = new();

    public static List<WindowInfo> Snapshot()
    {
        var result = new List<WindowInfo>();
        var processes = new HashSet<uint>();
        User32.EnumWindows((handle, _) =>
        {
            if (User32.IsWindowVisible(handle) && Read(handle, processes) is { } window)
                result.Add(window);
            return true;
        }, 0);
        foreach (var id in Processes.Keys.Except(processes))
            Processes.TryRemove(id, out _);
        return result;
    }

    public static WindowInfo? Read(nint handle) => Read(handle, null);

    private static WindowInfo? Read(nint handle, HashSet<uint>? processes)
    {
        if (!User32.IsWindow(handle))
            return null;
        var style = User32.GetWindowLongPtr(handle, User32.StyleEx).ToInt64();
        var info = new WindowInfo
        {
            Handle = handle,
            Title = TitleOf(handle),
            ClassName = ClassOf(handle),
            IsVisible = User32.IsWindowVisible(handle),
            IsCloaked = User32.DwmGetWindowAttribute(handle, 14, out var cloaked, sizeof(int)) == 0 && cloaked != 0,
            IsMinimized = User32.IsIconic(handle),
            HasOwner = User32.GetWindow(handle, 4) != 0,
            IsToolWindow = (style & User32.ToolWindow) != 0,
            IsAppWindow = (style & User32.AppWindow) != 0,
            CannotActivate = (style & User32.NoActivate) != 0,
        };
        if (!WindowRules.BelongsInDock(info))
            return info;

        User32.GetWindowThreadProcessId(handle, out var process);
        processes?.Add(process);
        var (path, appId) = Processes.GetOrAdd(process, ReadProcess);
        return info with { ExePath = path, AppId = AppIdOf(handle) ?? appId };
    }

    private static string TitleOf(nint handle)
    {
        var length = User32.GetWindowTextLength(handle);
        if (length == 0)
            return "";
        var text = new StringBuilder(length + 1);
        User32.GetWindowText(handle, text, text.Capacity);
        return text.ToString();
    }

    public static string ClassOf(nint handle)
    {
        var text = new StringBuilder(256);
        User32.GetClassName(handle, text, text.Capacity);
        return text.ToString();
    }

    private static (string?, string?) ReadProcess(uint id)
    {
        var process = Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, id);
        if (process == 0)
            return (null, null);
        try
        {
            var path = new StringBuilder(1024);
            var size = (uint)path.Capacity;
            var known = Kernel32.QueryFullProcessImageName(process, 0, path, ref size);
            return (known ? path.ToString() : null, PackageAppId(process));
        }
        finally
        {
            Kernel32.CloseHandle(process);
        }
    }

    private static string? PackageAppId(nint process)
    {
        try
        {
            uint length = 0;
            if (Kernel32.GetApplicationUserModelId(process, ref length, null) != 122 || length <= 1)
                return null;
            var text = new StringBuilder((int)length);
            return Kernel32.GetApplicationUserModelId(process, ref length, text) == 0 ? text.ToString() : null;
        }
        catch (EntryPointNotFoundException)
        {
            // Wine
            return null;
        }
    }

    private static string? AppIdOf(nint handle)
    {
        var type = typeof(IPropertyStore).GUID;
        if (Shell32.SHGetPropertyStoreForWindow(handle, type, out var result) != 0 || result is not IPropertyStore store)
            return null;
        try
        {
            if (store.GetValue(PropertyKey.AppId, out var value) != 0)
                return null;
            var text = value.Type == (ushort)VarEnum.VT_LPWSTR ? Marshal.PtrToStringUni(value.Pointer) : null;
            Shell32.PropVariantClear(ref value);
            return string.IsNullOrEmpty(text) ? null : text;
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }
}
