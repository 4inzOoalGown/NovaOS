using System.Runtime.InteropServices;

namespace NovaOS.Native.Interop;

internal static class PowrProf
{
    private const string Dll = "powrprof.dll";
    public const uint AccessScheme = 16;

    [DllImport(Dll)] public static extern uint PowerEnumerate(nint root, nint scheme, nint group, uint access, uint index, ref Guid buffer, ref uint size);
    [DllImport(Dll)] public static extern uint PowerGetActiveScheme(nint root, out nint scheme);
    [DllImport(Dll)] public static extern uint PowerSetActiveScheme(nint root, in Guid scheme);
    [DllImport(Dll)] public static extern uint PowerReadFriendlyName(nint root, in Guid scheme, nint group, nint setting, byte[]? buffer, ref uint size);
    [DllImport(Dll)] public static extern uint PowerReadACValueIndex(nint root, in Guid scheme, in Guid group, in Guid setting, out uint value);
    [DllImport(Dll)] public static extern uint PowerReadDCValueIndex(nint root, in Guid scheme, in Guid group, in Guid setting, out uint value);
    [DllImport(Dll)] public static extern uint PowerWriteACValueIndex(nint root, in Guid scheme, in Guid group, in Guid setting, uint value);
    [DllImport(Dll)] public static extern uint PowerWriteDCValueIndex(nint root, in Guid scheme, in Guid group, in Guid setting, uint value);
}
