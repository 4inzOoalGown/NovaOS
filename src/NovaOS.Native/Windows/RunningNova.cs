using System.Diagnostics;

namespace NovaOS.Native.Windows;

// Laufende Instanz von NovaOS in dieser Anmeldung
public static class RunningNova
{
    public const string MutexName = @"Local\NovaOS.Instance", ShowName = @"Local\NovaOS.Show", ExitName = @"Local\NovaOS.Exit";

    public static bool IsRunning
    {
        get
        {
            if (!Mutex.TryOpenExisting(MutexName, out var mutex))
                return false;
            mutex.Dispose();
            return true;
        }
    }

    // false = läuft nach Ablauf der Zeit noch
    public static async Task<bool> StopAsync(TimeSpan patience)
    {
        for (var watch = Stopwatch.StartNew(); IsRunning; await Task.Delay(200))
        {
            if (watch.Elapsed > patience)
                return false;
            if (EventWaitHandle.TryOpenExisting(ExitName, out var exit))
                using (exit)
                    exit.Set();
        }
        return true;
    }
}
