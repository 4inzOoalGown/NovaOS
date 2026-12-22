using System.Runtime.InteropServices;
using NovaOS.Core.Layout;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

public sealed record MonitorInfo(string Id, PixelRect Bounds, PixelRect WorkArea, double Scale, bool IsPrimary);

public static class Monitors
{
    public static List<MonitorInfo> All()
    {
        var result = new List<MonitorInfo>();
        User32.EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            if (Read(monitor) is { } info)
                result.Add(info);
            return true;
        }, 0);
        return result.OrderByDescending(monitor => monitor.IsPrimary).ThenBy(monitor => monitor.Bounds.Left).ToList();
    }

    public static MonitorInfo? Of(nint window) => Read(User32.MonitorFromWindow(window, 2));

    internal static string? IdOf(nint monitor) => Read(monitor)?.Id;

    private static MonitorInfo? Read(nint monitor)
    {
        var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
        if (!User32.GetMonitorInfo(monitor, ref info))
            return null;
        var scale = User32.GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 && dpi > 0 ? dpi / 96.0 : 1;
        return new MonitorInfo(info.Device, info.Monitor.ToPixelRect(), info.Work.ToPixelRect(), scale, (info.Flags & 1) != 0);
    }
}
