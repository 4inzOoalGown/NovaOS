using System.Runtime.InteropServices;
using System.Text;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct MemoryStatus
{
    public uint Length, Load;
    public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtended;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PowerStatus
{
    public byte AcLine, BatteryFlag, BatteryPercent, SystemFlag;
    public int BatteryLifeTime, BatteryFullLifeTime;
}

[StructLayout(LayoutKind.Sequential)]
internal struct IoCounters
{
    public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ProcessMemory
{
    public uint Length, PageFaults;
    public nuint PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonPagedPool, NonPagedPool, PageFile, PeakPageFile, Private, PrivateWorkingSet;
    public ulong SharedCommit;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PowerThrottlingState
{
    public uint Version, Control, State;
}

internal static class Kernel32
{
    private const string Dll = "kernel32.dll";
    public const uint QueryLimitedInformation = 0x1000;

    [DllImport(Dll)] public static extern nint OpenProcess(uint access, bool inherit, uint process);
    [DllImport(Dll, CharSet = CharSet.Unicode)] public static extern int RegisterApplicationRestart(string commandLine, uint flags);
    [DllImport(Dll)] public static extern int UnregisterApplicationRestart();
    [DllImport(Dll)] public static extern bool CloseHandle(nint handle);
    [DllImport(Dll)] public static extern bool GetProcessTimes(nint process, out long created, out long ended, out long kernel, out long user);
    [DllImport(Dll)] public static extern bool GetProcessIoCounters(nint process, out IoCounters counters);
    [DllImport(Dll)] public static extern bool K32GetProcessMemoryInfo(nint process, ref ProcessMemory memory, uint size);
    [DllImport(Dll)] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport(Dll)] public static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport(Dll)] public static extern bool GetSystemPowerStatus(out PowerStatus status);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder path, ref uint size);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern int GetApplicationUserModelId(nint process, ref uint length, StringBuilder? id);

    [DllImport("powrprof.dll", SetLastError = true)]
    public static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSDisconnectSession(nint server, int session, bool wait);

    public const uint Continuous = 0x80000000, SystemRequired = 1, DisplayRequired = 2;

    [DllImport(Dll)] public static extern nint GetCurrentProcess();
    [DllImport(Dll)] public static extern bool SetProcessInformation(nint process, int kind, ref PowerThrottlingState state, uint size);

    [DllImport("kernel32.dll")]
    public static extern uint SetThreadExecutionState(uint flags);
}
