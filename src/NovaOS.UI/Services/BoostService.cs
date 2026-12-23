using System.Diagnostics;
using System.IO;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Gaming;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Performance;
using NovaOS.Core.Settings;
using NovaOS.Native.Hardware;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Services;

// Schließt im Leistungsmodus gewählte Programme und öffnet sie danach wieder
public sealed class BoostService : IDisposable
{
    private static readonly TimeSpan ToSave = TimeSpan.FromSeconds(8), ToEnd = TimeSpan.FromSeconds(3), Settle = TimeSpan.FromSeconds(2);

    private readonly SettingsStore _settings;
    private readonly GamingService _gaming;
    private readonly UsageLog _log;
    private readonly List<string> _asked = [];
    private bool _disposed, _economy;

    public BoostService(SettingsStore settings, GamingService gaming, UsageLog log)
    {
        (_settings, _gaming, _log) = (settings, gaming, log);
        gaming.Changed += Follow;
        settings.Changed += OnSettingsChanged;
    }

    public BoostKind Kind { get; private set; }
    public bool IsBusy { get; private set; }
    public BoostResult? Result { get; private set; }
    public IReadOnlyList<string> NotReopened { get; private set; } = [];

    public event Action? Changed;
    // NovaOS selbst soll sparen
    public event Action<bool>? EconomyChanged;

    private BoostKind Wanted => NovaModules.IsOn(_settings.Current, NovaModule.Monitor) ? _gaming.Kind : BoostKind.None;

    public IReadOnlyList<string> Chosen(BoostKind kind) => kind switch
    {
        BoostKind.Gaming => _settings.Current.Boost.Gaming,
        BoostKind.Ai => _settings.Current.Boost.Ai,
        _ => [],
    };

    public void Choose(BoostKind kind, string path, bool on)
    {
        var chosen = BoostPrograms.With(Chosen(kind), path, on);
        if (kind == BoostKind.Gaming)
            _settings.Current.Boost.Gaming = chosen;
        else if (kind == BoostKind.Ai)
            _settings.Current.Boost.Ai = chosen;
    }

    // Spiele und Begleitprogramme bleiben immer offen
    public bool IsKept(string path) => GameList.IsGame(_gaming.Games, path)
        || (_gaming.Running is { } game && _gaming.Store.Of(game.Id).Profile?.Companion is { Length: > 0 } companion && path.Equals(companion, StringComparison.OrdinalIgnoreCase));

    public void Dispose()
    {
        _disposed = true;
        _gaming.Changed -= Follow;
        _settings.Changed -= OnSettingsChanged;
    }

    private async void Follow()
    {
        if (IsBusy || _disposed || Kind == Wanted)
            return;
        IsBusy = true;
        try
        {
            while (!_disposed && Kind != Wanted)
            {
                Kind = Wanted;
                Changed?.Invoke();
                UpdateEconomy();
                if (Kind == BoostKind.None)
                    await Reopen();
                else
                    await Close(Kind);
            }
        }
        catch (Exception error)
        {
            Log.Error("Leistungsmodus gestört", error);
        }
        finally
        {
            IsBusy = false;
            if (!_disposed)
                Changed?.Invoke();
        }
    }

    private async Task Close(BoostKind kind)
    {
        (Result, NotReopened) = (null, []);
        var chosen = Chosen(kind);
        if (chosen.Count == 0)
            return;
        var before = Used();
        var sources = await Task.Run(() => ProgramReader.Read([]));
        var programs = BoostPrograms.ToClose(ProgramUsages.Build(sources, _log, UsageService.Today), chosen, IsKept);
        if (programs.Count == 0 || _disposed)
            return;
        var endHidden = _settings.Current.Boost.EndHidden;
        var left = await Task.Run(() => Close(programs, endHidden));
        await Task.Delay(Settle);
        var closed = programs.Except(left).ToList();
        Result = new BoostResult(kind, Names(closed), Names(left), closed.Sum(program => program.Memory), before, Used());
        Log.Info($"Leistungsmodus: {closed.Count} Programme geschlossen, {left.Count} offen");
    }

    // Gibt zurück, was weiterläuft
    private List<ProgramUsage> Close(List<ProgramUsage> programs, bool endHidden)
    {
        foreach (var program in programs)
        {
            var windows = ProgramReader.Windows(program.Path!);
            foreach (var window in windows)
                WindowActions.Close(window.Handle);
            if (windows.Count > 0)
                Remember(program.Path!);
        }
        var left = Wait(programs, ToSave, wait: program => !endHidden || ProgramReader.Windows(program.Path!).Count > 0);
        if (!endHidden)
            return left;
        // Offene Fenster fragen vielleicht nach dem Speichern
        foreach (var program in left.Where(program => ProgramReader.Windows(program.Path!).Count == 0))
        {
            Remember(program.Path!);
            foreach (var process in ProgramReader.Running(program))
                ProcessReader.End(process);
        }
        return Wait(left, ToEnd, wait: program => ProgramReader.Windows(program.Path!).Count == 0);
    }

    private static List<ProgramUsage> Wait(List<ProgramUsage> programs, TimeSpan limit, Func<ProgramUsage, bool> wait)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var left = programs.Where(program => ProgramReader.Running(program).Count > 0).ToList();
            if (watch.Elapsed > limit || !left.Any(wait))
                return left;
            Thread.Sleep(250);
        }
    }

    private void Remember(string path)
    {
        if (!_asked.Contains(path, StringComparer.OrdinalIgnoreCase))
            _asked.Add(path);
    }

    private async Task Reopen()
    {
        var asked = _asked.ToArray();
        _asked.Clear();
        Result = null;
        if (asked.Length == 0 || !_settings.Current.Boost.Reopen)
            return;
        NotReopened = await Task.Run(() =>
        {
            var running = ProcessReader.Paths();
            return asked.Where(path => !running.Contains(path, StringComparer.OrdinalIgnoreCase) && !ShellActions.Open(path)).Select(path => Path.GetFileNameWithoutExtension(path)).ToList();
        });
    }

    private void UpdateEconomy()
    {
        var on = Kind != BoostKind.None && _settings.Current.Boost.Economy;
        if (on == _economy)
            return;
        _economy = on;
        EconomyChanged?.Invoke(on);
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null or BoostSettings)
            UpdateEconomy();
        if (section is null or ModuleSettings)
            Follow();
    }

    private static List<string> Names(IEnumerable<ProgramUsage> programs) => programs.Select(program => program.Name).ToList();

    private static long? Used() => SystemStatus.Memory() is { } memory ? (long)(memory.Total - memory.Available) : null;
}
