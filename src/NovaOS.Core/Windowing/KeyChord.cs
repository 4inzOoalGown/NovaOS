using NovaOS.Core.Settings;

namespace NovaOS.Core.Windowing;

// Tastenkombination mit virtuellem Tastencode
public readonly record struct KeyChord(bool Control, bool Alt, bool Shift, int Key)
{
    private const int Space = 0x20, Up = 0x26, D = 0x44, T = 0x54, W = 0x57;

    public static KeyChord? Of(LauncherKey key) => key switch
    {
        LauncherKey.CtrlAltSpace => new(true, true, false, Space),
        LauncherKey.CtrlSpace => new(true, false, false, Space),
        LauncherKey.AltSpace => new(false, true, false, Space),
        _ => null,
    };

    public static KeyChord? Of(OverviewKey key) => key switch
    {
        OverviewKey.CtrlAltW => new(true, true, false, W),
        OverviewKey.CtrlAltUp => new(true, true, false, Up),
        _ => null,
    };

    public static KeyChord? Of(DockKey key) => key switch
    {
        DockKey.CtrlAltD => new(true, true, false, D),
        DockKey.CtrlAltT => new(true, true, false, T),
        _ => null,
    };
}
