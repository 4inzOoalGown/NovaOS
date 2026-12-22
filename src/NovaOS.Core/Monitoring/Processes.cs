using NovaOS.Core.Search;

namespace NovaOS.Core.Monitoring;

// Momentaufnahme eines Prozesses, null = von Windows nicht freigegeben
public sealed record ProcessSample(int Id, string Name, long Memory, int Threads, TimeSpan? CpuTime = null, long? DiskBytes = null, string? Path = null, DateTime? Started = null);

public sealed record ProcessUsage(ProcessSample Process, double? Cpu, double? Disk);

public enum ProcessColumn { Name, Id, Cpu, Memory, Disk, Threads }

public static class ProcessTable
{
    // Verbrauch zwischen zwei Aufnahmen
    public static List<ProcessUsage> Compare(IReadOnlyList<ProcessSample> before, IReadOnlyList<ProcessSample> now, TimeSpan elapsed, int processors)
    {
        var known = before.ToDictionary(process => process.Id);
        return now.Select(process =>
        {
            if (elapsed <= TimeSpan.Zero || !known.TryGetValue(process.Id, out var old) || old.Name != process.Name || old.Started != process.Started)
                return new ProcessUsage(process, null, null);
            double? cpu = process.CpuTime - old.CpuTime is { } used ? Math.Clamp(100 * (used / elapsed) / Math.Max(1, processors), 0, 100) : null;
            double? disk = process.DiskBytes - old.DiskBytes is { } bytes ? Math.Max(0, bytes / elapsed.TotalSeconds) : null;
            return new ProcessUsage(process, cpu, disk);
        }).ToList();
    }

    public static List<ProcessUsage> Arrange(IEnumerable<ProcessUsage> processes, string filter, ProcessColumn column, bool descending)
    {
        var wanted = TextMatch.Normalize(filter).Trim();
        var shown = processes.Where(item => wanted.Length == 0
            || TextMatch.Normalize(item.Process.Name).Contains(wanted, StringComparison.Ordinal)
            || item.Process.Id.ToString() == wanted);
        if (column == ProcessColumn.Name)
        {
            var byName = StringComparer.CurrentCultureIgnoreCase;
            return (descending ? shown.OrderByDescending(item => item.Process.Name, byName) : shown.OrderBy(item => item.Process.Name, byName))
                .ThenBy(item => item.Process.Id).ToList();
        }
        double Value(ProcessUsage item) => column switch
        {
            ProcessColumn.Id => item.Process.Id,
            ProcessColumn.Cpu => item.Cpu ?? -1,
            ProcessColumn.Memory => item.Process.Memory,
            ProcessColumn.Disk => item.Disk ?? -1,
            _ => item.Process.Threads,
        };
        return (descending ? shown.OrderByDescending(Value) : shown.OrderBy(Value))
            .ThenBy(item => item.Process.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(item => item.Process.Id).ToList();
    }
}

// Prozesse und Dienste, die Windows braucht
public static class ProtectedItems
{
    private static readonly HashSet<string> Processes = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "Secure System", "Memory Compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso",
        "svchost", "dwm", "fontdrvhost", "MsMpEng", "NisSrv", "SecurityHealthService",
    };
    private static readonly HashSet<string> Services = new(StringComparer.OrdinalIgnoreCase)
    {
        "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "Power", "PlugPlay", "ProfSvc", "UserManager", "EventLog", "gpsvc", "BrokerInfrastructure",
        "SystemEventsBroker", "CoreMessagingRegistrar", "Schedule", "CryptSvc", "TrustedInstaller", "WinDefend", "WdNisSvc", "Sense", "SecurityHealthService",
        "wscsvc", "mpssvc", "BFE", "wuauserv", "UsoSvc", "WaaSMedicSvc", "BDESVC", "VaultSvc", "KeyIso",
    };

    public static bool IsProcess(int id, string name) => id <= 4 || Processes.Contains(name);

    public static bool IsService(string name) => Services.Contains(name.Split('_')[0]);
}
