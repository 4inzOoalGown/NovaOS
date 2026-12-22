using System.Runtime.InteropServices;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct ServiceStatus
{
    public nint Name, Title;
    public uint Type, State, Accepts, ExitCode, SpecificExitCode, CheckPoint, WaitHint, Process, Flags;
}

internal static class Advapi32
{
    private const string Dll = "advapi32.dll";
    public const uint EnumerateServices = 0x4, QueryConfig = 0x1;

    [DllImport(Dll, EntryPoint = "OpenSCManagerW", CharSet = CharSet.Unicode)]
    public static extern nint OpenSCManager(string? machine, string? database, uint access);

    [DllImport(Dll, EntryPoint = "OpenServiceW", CharSet = CharSet.Unicode)]
    public static extern nint OpenService(nint manager, string name, uint access);

    [DllImport(Dll, EntryPoint = "EnumServicesStatusExW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool EnumServicesStatusEx(nint manager, int level, uint type, uint state, nint buffer, uint size, out uint needed, out uint count, ref uint resume, string? group);

    [DllImport(Dll, EntryPoint = "QueryServiceConfigW", SetLastError = true)]
    public static extern bool QueryServiceConfig(nint service, nint buffer, uint size, out uint needed);

    [DllImport(Dll)] public static extern bool CloseServiceHandle(nint handle);
}
