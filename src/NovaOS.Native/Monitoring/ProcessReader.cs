using System.ComponentModel;
using System.Diagnostics;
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

    // Nur die Pfade laufender Programme
    public static HashSet<string> Paths()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
            using (process)
            {
                var handle = process.Id <= 4 ? 0 : Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, (uint)process.Id);
                if (handle == 0)
                    continue;
                if (PathOf(handle) is { } path)
                    result.Add(path);
                Kernel32.CloseHandle(handle);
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
