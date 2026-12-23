using System.Text.RegularExpressions;
using NovaOS.Core.Changes;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Monitoring;

// Zeit im Vordergrund je Programm und Tag
public sealed class UsageLog
{
    public const int KeptDays = 30;

    private readonly string _path;
    private Dictionary<string, Dictionary<DateOnly, int>> _programs = new(StringComparer.OrdinalIgnoreCase);

    public UsageLog(string path)
    {
        _path = path;
        if (!JsonFile.TryRead<Dictionary<string, Dictionary<DateOnly, int>>>(path, out var saved))
            JsonFile.TryRead(JsonFile.BackupPath(path), out saved);
        foreach (var (name, days) in saved ?? [])
            if (name.Length > 0 && days is not null)
                _programs[name] = days.Where(day => day.Value > 0).ToDictionary();
    }

    public int Days => _programs.Values.SelectMany(days => days.Keys).Distinct().Count();

    public void Add(string program, TimeSpan time, DateOnly day)
    {
        if (program.Length == 0 || time <= TimeSpan.Zero)
            return;
        if (!_programs.TryGetValue(program, out var days))
            _programs[program] = days = [];
        days[day] = days.GetValueOrDefault(day) + (int)time.TotalSeconds;
    }

    public TimeSpan Of(string program, DateOnly from) =>
        TimeSpan.FromSeconds(_programs.TryGetValue(program, out var days) ? days.Where(day => day.Key >= from).Sum(day => (long)day.Value) : 0);

    public void Save(DateOnly today)
    {
        var oldest = today.AddDays(1 - KeptDays);
        _programs = _programs.Select(entry => (entry.Key, Days: entry.Value.Where(day => day.Key >= oldest).ToDictionary()))
            .Where(entry => entry.Days.Count > 0).ToDictionary(entry => entry.Key, entry => entry.Days, StringComparer.OrdinalIgnoreCase);
        JsonFile.Write(_path, _programs, keepBackup: true);
    }

    public void Clear()
    {
        _programs.Clear();
        File.Delete(_path);
        File.Delete(JsonFile.BackupPath(_path));
    }
}

public enum UsageVerdict { Windows, Nova, Used, Open, Unused, Background, Unknown }

// Alle Prozesse eines Programms zusammen
public sealed record ProgramUsage(string Name, string? Path, long Memory, IReadOnlyList<ProcessSample> Processes, TimeSpan Used, UsageVerdict Verdict,
    StartupEntry? Startup = null, ParkedStartup? Parked = null, bool IsService = false)
{
    public bool StartsItself => Startup is not null || IsService;
    public bool IsNotable => Verdict is UsageVerdict.Unused or UsageVerdict.Background;
    public bool CanEnd => Verdict is not (UsageVerdict.Windows or UsageVerdict.Nova) && !IsService;
}

public sealed record UsageSources(IReadOnlyList<ProcessSample> Processes, IReadOnlySet<string> WithWindow, IReadOnlyList<StartupEntry> Startup,
    IReadOnlyList<ParkedStartup> Parked, IReadOnlySet<int> Services, IReadOnlyList<string> WindowsFolders, string Own);

public static class ProgramUsages
{
    public const int Period = 7, DaysNeeded = 3;
    private static readonly TimeSpan Enough = TimeSpan.FromMinutes(1);

    public static List<ProgramUsage> Build(UsageSources sources, UsageLog log, DateOnly today)
    {
        var known = log.Days >= DaysNeeded;
        return sources.Processes.GroupBy(process => process.Path ?? process.Name, StringComparer.OrdinalIgnoreCase).Select(group =>
        {
            var processes = group.ToList();
            var (name, path) = (processes[0].Name, processes[0].Path);
            var used = log.Of(name, today.AddDays(1 - Period));
            var startup = sources.Startup.FirstOrDefault(entry => Starts(entry.Command, name));
            var parked = startup is null ? sources.Parked.FirstOrDefault(entry => Starts(entry.Value?.Data ?? entry.File ?? "", name)) : null;
            var service = processes.Any(process => sources.Services.Contains(process.Id));
            var verdict = path is not null && path.Equals(sources.Own, StringComparison.OrdinalIgnoreCase) ? UsageVerdict.Nova
                : path is null || processes.Any(process => ProtectedItems.IsProcess(process.Id, process.Name)) || sources.WindowsFolders.Any(folder => IsIn(path, folder)) ? UsageVerdict.Windows
                : used >= Enough ? UsageVerdict.Used
                : path is not null && sources.WithWindow.Contains(path) ? UsageVerdict.Open
                : startup is null && !service ? UsageVerdict.Unknown
                : known ? UsageVerdict.Unused : UsageVerdict.Background;
            return new ProgramUsage(name, path, processes.Sum(process => process.Memory), processes, used, verdict, startup, parked, service);
        }).OrderByDescending(program => program.Memory).ThenBy(program => program.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Auch „Update.exe --processStart Programm.exe“ und Verknüpfungen
    public static bool Starts(string command, string name) =>
        Regex.IsMatch(command, $@"(^|[\\/""\s=]){Regex.Escape(name)}\.(exe|lnk)($|[""\s,])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static bool IsIn(string path, string folder) => folder.Length > 0 && path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
}
