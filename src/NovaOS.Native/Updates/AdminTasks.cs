using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Updates;

namespace NovaOS.Native.Updates;

public enum AdminResult { Done = 0, Failed = 1, Refused = 2, Skipped = 10, Disabled = 11, Declined = 12 }

// Einzelne Aufgaben mit Administratorrechten, danach endet der Prozess
public static class AdminTasks
{
    private const string RestorePoints = @"winmgmts:{impersonationLevel=impersonate}!\\.\root\default:SystemRestore";
    private const int ModifySettings = 12, BeginSystemChange = 100, Cancelled = 1223;
    private const uint ServiceDisabled = 0x80070422;

    // Start über die Benutzerkontensteuerung
    public static AdminResult Start(string program, string arguments)
    {
        Log.Info($"Administratorrechte angefragt: {arguments}");
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = true, Verb = "runas" });
            if (process is null)
                return AdminResult.Failed;
            process.WaitForExit();
            var result = Enum.IsDefined((AdminResult)process.ExitCode) ? (AdminResult)process.ExitCode : AdminResult.Failed;
            Log.Info($"Ergebnis: {result}");
            return result;
        }
        catch (Win32Exception error)
        {
            if (error.NativeErrorCode == Cancelled)
                return AdminResult.Declined;
            Log.Error("Administratorrechte nicht erhalten", error);
            return AdminResult.Failed;
        }
    }

    public static Task<AdminResult> CreateRestorePointAsync(string program) =>
        Task.Run(() => Start(program, StartOptions.RestorePointName));

    // Läuft im Prozess mit Administratorrechten
    public static AdminResult Run(StartOptions options)
    {
        try
        {
            return options.Command == StartCommand.Policies ? WritePolicies(options.Values) : CreateRestorePoint();
        }
        catch (Exception error)
        {
            return unchecked((uint)error.HResult) == ServiceDisabled ? AdminResult.Disabled : AdminResult.Failed;
        }
    }

    private static AdminResult WritePolicies(string? text)
    {
        if (UpdateRules.FromText(text) is not { } changes)
            return AdminResult.Refused;
        foreach (var (key, name, value) in changes)
        {
            var path = key[UpdateRules.MachinePrefix.Length..];
            if (value is null)
            {
                using var present = Registry.LocalMachine.OpenSubKey(path, writable: true);
                present?.DeleteValue(name, throwOnMissingValue: false);
                continue;
            }
            using var opened = Registry.LocalMachine.CreateSubKey(path);
            if (value.Kind == "String")
                opened.SetValue(name, value.Data, RegistryValueKind.String);
            else
                opened.SetValue(name, int.Parse(value.Data, CultureInfo.InvariantCulture), RegistryValueKind.DWord);
        }
        return AdminResult.Done;
    }

    private static AdminResult CreateRestorePoint()
    {
        dynamic restore = Marshal.BindToMoniker(RestorePoints);
        var before = Newest(restore);
        int code = Convert.ToInt32(restore.CreateRestorePoint("NovaOS", ModifySettings, BeginSystemChange));
        if (unchecked((uint)code) == ServiceDisabled || code == (int)(ServiceDisabled & 0xFFFF))
            return AdminResult.Disabled;
        if (code != 0)
            return AdminResult.Failed;
        return Newest(restore) > before ? AdminResult.Done : AdminResult.Skipped;
    }

    private static long Newest(dynamic restore)
    {
        var newest = 0L;
        foreach (var point in restore.Instances_())
            newest = Math.Max(newest, Convert.ToInt64(point.SequenceNumber));
        return newest;
    }
}
