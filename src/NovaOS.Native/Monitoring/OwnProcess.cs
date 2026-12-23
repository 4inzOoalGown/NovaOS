using System.Runtime.InteropServices;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Monitoring;

public static class OwnProcess
{
    private const int PowerThrottling = 4;

    // Sparsam rechnen, false = von Windows nicht unterstützt
    public static bool SetEconomy(bool on)
    {
        var state = new PowerThrottlingState { Version = 1, Control = on ? 1u : 0, State = on ? 1u : 0 };
        return Kernel32.SetProcessInformation(Kernel32.GetCurrentProcess(), PowerThrottling, ref state, (uint)Marshal.SizeOf(state));
    }

    public static void FreeMemory() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
}
