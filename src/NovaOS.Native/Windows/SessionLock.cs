using System.Runtime.InteropServices;

namespace NovaOS.Native.Windows;

// Meldet Sperren und Entsperren der Sitzung
public static class SessionLock
{
    public const int Message = 0x2B1;
    private const int Locked = 7, Unlocked = 8;

    public static bool Watch(nint window) => WTSRegisterSessionNotification(window, 0);

    public static void Unwatch(nint window) => WTSUnRegisterSessionNotification(window);

    // null = andere Meldung
    public static bool? IsLocked(int reason) => reason switch { Locked => true, Unlocked => false, _ => null };

    [DllImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSRegisterSessionNotification(nint window, uint flags);

    [DllImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSUnRegisterSessionNotification(nint window);
}
