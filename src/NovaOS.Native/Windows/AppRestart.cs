using System.ComponentModel;
using System.Diagnostics;
using NovaOS.Core;
using NovaOS.Core.Diagnostics;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Neustart von NovaOS nach einem Absturz
public static class AppRestart
{
    private const uint NoPatch = 4, NoReboot = 8;

    // Windows bietet nach Absturz oder Hänger den Neustart an
    public static void Register() => Kernel32.RegisterApplicationRestart($"{StartOptions.AfterName}=0", NoPatch | NoReboot);

    public static bool Now(string arguments = "")
    {
        Kernel32.UnregisterApplicationRestart();
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"{StartOptions.AfterName}={Environment.ProcessId} {arguments}".TrimEnd()) { UseShellExecute = false });
            return process is not null;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            Log.Error("Neustart von NovaOS fehlgeschlagen", error);
            return false;
        }
    }

    // Vorgänger zu Ende laufen lassen
    public static void WaitFor(int process)
    {
        if (process <= 0)
            return;
        try
        {
            using var old = Process.GetProcessById(process);
            old.WaitForExit(TimeSpan.FromSeconds(15));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
        }
    }
}
