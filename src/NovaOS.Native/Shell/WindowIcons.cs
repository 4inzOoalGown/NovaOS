using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

public static class WindowIcons
{
    private const uint GetIcon = 0x7F, AbortIfHung = 2;

    // Fremdes Handle, nicht freigeben
    public static nint HandleOf(nint window)
    {
        foreach (var kind in new nint[] { 1, 2, 0 })
            if (User32.SendMessageTimeout(window, GetIcon, kind, 0, AbortIfHung, 100, out var icon) != 0 && icon != 0)
                return icon;
        var large = User32.GetClassLongPtr(window, -14);
        return large != 0 ? large : User32.GetClassLongPtr(window, -34);
    }
}
