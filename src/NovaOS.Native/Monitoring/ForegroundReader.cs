using System.Runtime.InteropServices;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Monitoring;

public static class ForegroundReader
{
    // null = niemand am PC oder nicht lesbar
    public static string? Program(TimeSpan away)
    {
        var input = new LastInput { Length = (uint)Marshal.SizeOf<LastInput>() };
        if (User32.GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount - input.Time) > away.TotalMilliseconds)
            return null;
        var window = User32.GetForegroundWindow();
        if (window == 0)
            return null;
        User32.GetWindowThreadProcessId(window, out var process);
        return ProcessReader.PathOf(process) is { } path ? Path.GetFileNameWithoutExtension(path) : null;
    }
}
