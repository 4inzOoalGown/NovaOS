using NovaOS.Core.Windowing;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Globale Tastenkombinationen
public sealed class HotKeys(nint window) : IDisposable
{
    public const int Message = 0x0312;
    private const uint Alt = 1, Control = 2, Shift = 4, NoRepeat = 0x4000;
    private readonly HashSet<int> _registered = [];

    // false = Kombination belegt, null entfernt sie
    public bool Set(int id, KeyChord? chord)
    {
        if (_registered.Remove(id))
            User32.UnregisterHotKey(window, id);
        if (chord is not { } keys)
            return true;
        var modifiers = (keys.Control ? Control : 0) | (keys.Alt ? Alt : 0) | (keys.Shift ? Shift : 0) | NoRepeat;
        if (!User32.RegisterHotKey(window, id, modifiers, (uint)keys.Key))
            return false;
        _registered.Add(id);
        return true;
    }

    public void Dispose()
    {
        foreach (var id in _registered)
            User32.UnregisterHotKey(window, id);
        _registered.Clear();
    }
}
