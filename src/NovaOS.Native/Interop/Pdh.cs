using System.Runtime.InteropServices;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Explicit, Size = 16)]
internal struct CounterValue
{
    [FieldOffset(0)] public uint Status;
    [FieldOffset(8)] public double Double;
}

[StructLayout(LayoutKind.Sequential)]
internal struct CounterItem
{
    public nint Name;
    public CounterValue Value;
}

internal static class Pdh
{
    private const string Dll = "pdh.dll";
    public const uint FormatDouble = 0x200, MoreData = 0x800007D2;

    [DllImport(Dll, EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    public static extern uint PdhOpenQuery(string? source, nint user, out nint query);

    [DllImport(Dll, EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    public static extern uint PdhAddEnglishCounter(nint query, string path, nint user, out nint counter);

    [DllImport(Dll)] public static extern uint PdhCollectQueryData(nint query);
    [DllImport(Dll)] public static extern uint PdhGetFormattedCounterValue(nint counter, uint format, nint type, out CounterValue value);
    [DllImport(Dll, EntryPoint = "PdhGetFormattedCounterArrayW")]
    public static extern uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint size, ref uint count, nint items);
    [DllImport(Dll)] public static extern uint PdhCloseQuery(nint query);
}
