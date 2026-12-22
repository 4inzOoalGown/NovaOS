using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using NovaOS.Core.Monitoring;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Monitoring;

// Autostart, nur lesend
public static class StartupReader
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static List<StartupEntry> Read() =>
    [
        .. FromRegistry(RegistryHive.CurrentUser, RegistryView.Default, StartupSource.UserRegistry),
        .. FromRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, StartupSource.MachineRegistry),
        .. FromRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, StartupSource.MachineRegistry),
        .. FromFolder(Environment.SpecialFolder.Startup, StartupSource.UserFolder),
        .. FromFolder(Environment.SpecialFolder.CommonStartup, StartupSource.MachineFolder),
    ];

    private static List<StartupEntry> FromRegistry(RegistryHive hive, RegistryView view, StartupSource source)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var key = root.OpenSubKey(RunKey);
            return key?.GetValueNames().Where(name => name.Length > 0)
                .Select(name => new StartupEntry(name, key.GetValue(name)?.ToString() ?? "", source)).ToList() ?? [];
        }
        catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static List<StartupEntry> FromFolder(Environment.SpecialFolder folder, StartupSource source)
    {
        try
        {
            var path = Environment.GetFolderPath(folder);
            return !Directory.Exists(path) ? [] : new DirectoryInfo(path).EnumerateFiles()
                .Where(file => (file.Attributes & FileAttributes.Hidden) == 0)
                .Select(file => new StartupEntry(Path.GetFileNameWithoutExtension(file.Name), $"\"{file.FullName}\"", source)).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}

public static class ServiceReader
{
    private const uint Win32Services = 0x30, AllStates = 3, AcceptStop = 1;

    // null = nicht lesbar
    public static List<ServiceEntry>? Read()
    {
        var manager = Advapi32.OpenSCManager(null, null, Advapi32.EnumerateServices);
        if (manager == 0)
            return null;
        nint buffer = 0;
        try
        {
            uint resume = 0;
            Advapi32.EnumServicesStatusEx(manager, 0, Win32Services, AllStates, 0, 0, out var needed, out _, ref resume, null);
            if (needed == 0)
                return null;
            var size = needed + 16384;
            buffer = Marshal.AllocHGlobal((int)size);
            resume = 0;
            if (!Advapi32.EnumServicesStatusEx(manager, 0, Win32Services, AllStates, buffer, size, out _, out var count, ref resume, null))
                return null;
            var length = Marshal.SizeOf<ServiceStatus>();
            var result = new List<ServiceEntry>((int)count);
            for (var index = 0; index < count; index++)
            {
                var status = Marshal.PtrToStructure<ServiceStatus>(buffer + index * length);
                var name = Marshal.PtrToStringUni(status.Name) ?? "";
                result.Add(new ServiceEntry(name, Marshal.PtrToStringUni(status.Title) ?? name, StateOf(status.State), StartOf(manager, name), (int)status.Process, (status.Accepts & AcceptStop) != 0));
            }
            return result.OrderBy(service => service.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Advapi32.CloseServiceHandle(manager);
        }
    }

    // Über die Benutzerkontensteuerung. false = abgelehnt oder gesperrt
    public static async Task<bool> ControlAsync(string name, bool start)
    {
        if (!start && ProtectedItems.IsService(name) || name.Any(c => !char.IsLetterOrDigit(c) && c is not ('_' or '-' or '.' or ' ' or '$')))
            return false;
        try
        {
            var command = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), $"{(start ? "start" : "stop")} \"{name}\"")
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var process = Process.Start(command);
            if (process is null)
                return false;
            await process.WaitForExitAsync();
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    private static ServiceStart StartOf(nint manager, string name)
    {
        var service = Advapi32.OpenService(manager, name, Advapi32.QueryConfig);
        if (service == 0)
            return ServiceStart.Unknown;
        nint buffer = 0;
        try
        {
            Advapi32.QueryServiceConfig(service, 0, 0, out var needed);
            if (needed < 8)
                return ServiceStart.Unknown;
            buffer = Marshal.AllocHGlobal((int)needed);
            return !Advapi32.QueryServiceConfig(service, buffer, needed, out _) ? ServiceStart.Unknown : Marshal.ReadInt32(buffer, 4) switch
            {
                0 or 1 or 2 => ServiceStart.Automatic,
                3 => ServiceStart.Manual,
                4 => ServiceStart.Disabled,
                _ => ServiceStart.Unknown,
            };
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Advapi32.CloseServiceHandle(service);
        }
    }

    private static ServiceState StateOf(uint state) => state switch
    {
        1 => ServiceState.Stopped,
        2 or 5 => ServiceState.Starting,
        3 or 6 => ServiceState.Stopping,
        4 => ServiceState.Running,
        7 => ServiceState.Paused,
        _ => ServiceState.Unknown,
    };
}
