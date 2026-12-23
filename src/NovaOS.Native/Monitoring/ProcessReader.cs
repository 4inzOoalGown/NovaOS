using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using NovaOS.Core.Monitoring;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Monitoring;

public static class ProcessReader
{
    public static List<ProcessSample> Read()
    {
        var result = new List<ProcessSample>();
        foreach (var process in Process.GetProcesses())
            using (process)
                try
                {
                    var sample = new ProcessSample(process.Id, process.ProcessName, process.WorkingSet64, process.Threads.Count);
                    if (process.Id != 0)
                        result.Add(Details(sample));
                }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception)
                {
                }
        return result;
    }

    // Speicher ohne geteilte Teile, wie im Task-Manager. Ältere Windows-Versionen liefern ihn nicht
    public static List<ProcessSample> ReadPrivate() => Read().Select(sample => PrivateMemory(sample.Id) is { } memory ? sample with { Memory = memory } : sample).ToList();

    private static long? PrivateMemory(int id)
    {
        var handle = Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, (uint)id);
        if (handle == 0)
            return null;
        var size = (uint)Marshal.SizeOf<ProcessMemory>();
        var memory = new ProcessMemory { Length = size };
        var done = Kernel32.K32GetProcessMemoryInfo(handle, ref memory, size);
        Kernel32.CloseHandle(handle);
        return done && memory.PrivateWorkingSet > 0 ? (long)memory.PrivateWorkingSet : null;
    }

    public static string? PathOf(uint id)
    {
        var handle = id <= 4 ? 0 : Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, id);
        if (handle == 0)
            return null;
        var path = PathOf(handle);
        Kernel32.CloseHandle(handle);
        return path;
    }

    // Nur die Pfade laufender Programme
    public static HashSet<string> Paths()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
            using (process)
            {
                if (PathOf((uint)process.Id) is { } path)
                    result.Add(path);
            }
        return result;
    }

    // false = beendet oder von Windows abgelehnt
    public static bool End(ProcessSample sample)
    {
        if (ProtectedItems.IsProcess(sample.Id, sample.Name))
            return false;
        try
        {
            using var process = Process.GetProcessById(sample.Id);
            if (process.ProcessName != sample.Name)
                return false;
            process.Kill();
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    private static string? PathOf(nint handle)
    {
        var path = new StringBuilder(1024);
        var size = (uint)path.Capacity;
        return Kernel32.QueryFullProcessImageName(handle, 0, path, ref size) ? path.ToString() : null;
    }

    private static ProcessSample Details(ProcessSample sample)
    {
        var handle = Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, (uint)sample.Id);
        if (handle == 0)
            return sample;
        try
        {
            if (Kernel32.GetProcessTimes(handle, out var created, out _, out var kernel, out var user))
                sample = sample with { CpuTime = TimeSpan.FromTicks(kernel + user), Started = created > 0 ? DateTime.FromFileTimeUtc(created) : null };
            if (Kernel32.GetProcessIoCounters(handle, out var io))
                sample = sample with { DiskBytes = (long)(io.ReadBytes + io.WriteBytes) };
            return sample with { Path = PathOf(handle) };
        }
        finally
        {
            Kernel32.CloseHandle(handle);
        }
    }
}
