using System.Runtime.InteropServices;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct XInputState
{
    public uint Packet;
    public ushort Buttons;
    public byte LeftTrigger, RightTrigger;
    public short LeftX, LeftY, RightX, RightY;
}

internal static class XInput
{
    [DllImport("xinput1_4.dll")] public static extern uint XInputGetState(uint user, out XInputState state);
}
