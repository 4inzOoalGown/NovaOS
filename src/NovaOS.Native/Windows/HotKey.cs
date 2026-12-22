using NovaOS.Core.Settings;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Globale Tastenkombination
public sealed class HotKey(nint window) : IDisposable
{
    public const int Message = 0x0312;
    private const int Id = 0x4E4F;
    private const uint Alt = 1, Control = 2, NoRepeat = 0x4000, Space = 0x20;
    private bool _registered;

    // false = Kombination belegt
    public bool Register(LauncherKey key)
    {
        Dispose();
        uint modifiers = key switch
        {
            LauncherKey.CtrlAltSpace => Control | Alt,
            LauncherKey.CtrlSpace => Control,
            LauncherKey.AltSpace => Alt,
            _ => 0,
        };
        if (modifiers == 0)
            return true;
        _registered = User32.RegisterHotKey(window, Id, modifiers | NoRepeat, Space);
        return _registered;
    }

    public void Dispose()
    {
        if (_registered)
            User32.UnregisterHotKey(window, Id);
        _registered = false;
    }
}
