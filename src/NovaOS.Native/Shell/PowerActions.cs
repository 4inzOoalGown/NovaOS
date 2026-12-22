using System.ComponentModel;
using System.Diagnostics;
using NovaOS.Core.Diagnostics;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

public enum PowerAction { Lock, SwitchUser, SignOut, Sleep, Restart, ShutDown }

public static class PowerActions
{
    public static bool NeedsConfirmation(PowerAction action) =>
        action is PowerAction.SignOut or PowerAction.Restart or PowerAction.ShutDown;

    public static bool Run(PowerAction action)
    {
        Log.Info($"Energieaktion {action}");
        return action switch
        {
            PowerAction.Lock => User32.LockWorkStation(),
            PowerAction.SwitchUser => Kernel32.WTSDisconnectSession(0, -1, false),
            PowerAction.Sleep => Kernel32.SetSuspendState(false, false, false),
            PowerAction.SignOut => Shutdown("/l"),
            PowerAction.Restart => Shutdown("/r /t 0"),
            _ => Shutdown("/s /t 0"),
        };
    }

    private static bool Shutdown(string arguments)
    {
        try
        {
            var path = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
            using var process = Process.Start(new ProcessStartInfo(path, arguments) { CreateNoWindow = true, UseShellExecute = false });
            return true;
        }
        catch (Win32Exception error)
        {
            Log.Error("shutdown.exe nicht gestartet", error);
            return false;
        }
    }
}
