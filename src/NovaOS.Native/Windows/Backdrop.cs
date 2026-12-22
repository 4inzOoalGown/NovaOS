using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

public enum BackdropKind { Mica = 2, Acrylic = 3 }

// Glaseffekte von Windows 11 ab 22H2
public static class Backdrop
{
    private const int NonClientRendering = 2, DarkMode = 20, CornerPreference = 33, BackdropType = 38;

    public static bool IsAllowed { get; set; } = true;

    public static bool IsSupported => IsAllowed && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);

    public static bool Apply(nint window, BackdropKind kind, bool dark)
    {
        SetDark(window, dark);
        if (!IsSupported)
            return false;
        Set(window, NonClientRendering, 2);
        Set(window, CornerPreference, 2);
        var margins = new Rect { Left = -1, Top = -1, Right = -1, Bottom = -1 };
        return User32.DwmExtendFrameIntoClientArea(window, ref margins) == 0 && Set(window, BackdropType, (int)kind);
    }

    public static void SetDark(nint window, bool dark) => Set(window, DarkMode, dark ? 1 : 0);

    // Glas auch bei inaktivem Fenster
    public static void KeepActiveLook(nint window)
    {
        if (IsSupported)
            User32.DefWindowProc(window, WindowPlacement.NcActivate, 1, -1);
    }

    private static bool Set(nint window, int attribute, int value) =>
        User32.DwmSetWindowAttribute(window, attribute, ref value, sizeof(int)) == 0;
}
