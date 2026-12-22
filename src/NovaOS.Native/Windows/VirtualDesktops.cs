using System.Runtime.InteropServices;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

public enum DesktopAction { ShowAll, Previous, Next, Create, CloseCurrent }

// Windows bietet zum Wechseln virtueller Desktops keine Programmierschnittstelle.
// NovaOS löst deshalb auf Wunsch die offiziellen Tastenkombinationen aus.
public static class VirtualDesktops
{
    private const ushort Win = 0x5B, Control = 0x11, Tab = 0x09, Left = 0x25, Right = 0x27, D = 0x44, F4 = 0x73;

    // false = Windows hat die Eingabe nicht angenommen
    public static bool Send(DesktopAction action)
    {
        ushort[] keys = action switch
        {
            DesktopAction.ShowAll => [Win, Tab],
            DesktopAction.Previous => [Win, Control, Left],
            DesktopAction.Next => [Win, Control, Right],
            DesktopAction.Create => [Win, Control, D],
            _ => [Win, Control, F4],
        };
        var inputs = keys.Select(key => Key(key, up: false)).Concat(keys.Reverse().Select(key => Key(key, up: true))).ToArray();
        return User32.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<KeyInput>()) == inputs.Length;
    }

    private static KeyInput Key(ushort key, bool up) => new()
    {
        Type = 1,
        Key = key,
        Flags = (up ? 2u : 0) | (key is Left or Right or Win ? 1u : 0),
    };
}
