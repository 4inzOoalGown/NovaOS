using System.IO;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Gaming;
using NovaOS.Core.Performance;
using NovaOS.Core.Settings;
using NovaOS.Native.Gaming;
using NovaOS.Native.Hardware;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Shell;

namespace NovaOS.UI.Services;

// Spielebibliothek, Spielzeit und Gaming-Modus
public sealed class GamingService : IDisposable
{
    private const int SaveEvery = 6;

    private readonly SettingsStore _settings;
    private readonly AppService _apps;
    private readonly GamingMode _mode;
    private readonly GameTracker _tracker;
    private readonly DispatcherTimer _timer;
    private readonly SystemStatus _system = new();
    private PerformanceReader? _performance;
    private List<Game> _installed = [];
    private IReadOnlyCollection<string> _programs = [];
    private bool _busy, _disposed;
    private int _ticks;

    public GamingService(SettingsStore settings, AppService apps, IValueStore store, NovaPaths paths, Dispatcher dispatcher, TimeSpan? interval = null, ChangeJournal? journal = null)
    {
        (_settings, _apps) = (settings, apps);
        Store = new GameStore(paths.Games);
        _mode = OpenMode(store, paths.GamingChanges, journal);
        var every = interval ?? TimeSpan.FromSeconds(10);
        _tracker = new GameTracker(every);
        _tracker.Started += _ => Apply();
        _tracker.Played += (game, time) => Store.AddTime(game.Id, time, DateTime.UtcNow);
        _tracker.Ended += OnEnded;
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = every };
        _timer.Tick += (_, _) => Look();
        settings.Changed += OnSettingsChanged;
    }

    public GameStore Store { get; }
    public IReadOnlyList<Game> Games => [.. _installed, .. Store.Own];
    public Game? Running => _tracker.Current;
    public BoostKind Manual { get; private set; }
    public BoostKind Kind { get; private set; }
    public bool IsManual => Manual == BoostKind.Gaming;
    public bool IsModeOn => Kind == BoostKind.Gaming;

    public event Action? Changed;

    public async Task ReloadAsync()
    {
        try
        {
            var apps = _apps.Catalog.Apps;
            _installed = await Task.Run(() => InstalledGames.Read(apps));
        }
        catch (Exception error)
        {
            Log.Error("Spiele nicht gelesen", error);
        }
        Refresh();
    }

    // Nach Änderungen an der Bibliothek
    public void Refresh()
    {
        if (_disposed)
            return;
        _timer.IsEnabled = _settings.Current.Gaming.Detect && NovaModules.IsOn(_settings.Current, NovaModule.Gaming) && Games.Count > 0;
        if (!_timer.IsEnabled)
            _tracker.End();
        Changed?.Invoke();
    }

    public bool Start(Game game)
    {
        if (!ShellActions.Open(game.Target, arguments: game.Arguments))
            return false;
        if (Store.Of(game.Id).Profile?.Companion is { Length: > 0 } companion && !_programs.Contains(companion, StringComparer.OrdinalIgnoreCase) && !ShellActions.Open(companion))
            Log.Error($"Begleitprogramm nicht gestartet: {Path.GetFileName(companion)}");
        return true;
    }

    public void SetManual(BoostKind kind)
    {
        Manual = kind;
        Apply();
    }

    public void SetData(string id, GameData data)
    {
        Store.Set(id, data);
        if (Running?.Id == id)
            Apply();
        else
            Changed?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _settings.Changed -= OnSettingsChanged;
        _timer.Stop();
        Manual = BoostKind.None;
        _tracker.End();
        Apply();
        _disposed = true;
        if (!_busy)
            _performance?.Dispose();
    }

    private static GamingMode OpenMode(IValueStore store, string path, ChangeJournal? journal)
    {
        try
        {
            return new GamingMode(store, path, journal);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Error("Energiesparplan nicht zurückgestellt", error);
            return new GamingMode(store, path + ".neu", journal);
        }
    }

    private async void Look()
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            var games = Games;
            var current = Running;
            var (programs, running, sample) = await Task.Run(() =>
            {
                var paths = ProcessReader.Paths();
                var found = GameList.Running(games, paths, current?.Id);
                return (paths, found, found is null ? null : Measure());
            });
            if (_disposed)
                return;
            _programs = programs;
            _tracker.Update(running, sample, DateTime.UtcNow);
            if (Running is not null && ++_ticks % SaveEvery == 0)
                Store.Save();
        }
        catch (Exception error)
        {
            Log.Error("Laufende Spiele nicht geprüft", error);
        }
        finally
        {
            _busy = false;
            if (_disposed)
                _performance?.Dispose();
        }
    }

    private GameSample Measure()
    {
        _performance ??= new PerformanceReader();
        _performance.Collect();
        return new GameSample(_system.CpuPercent(), _performance.Gpu, SystemStatus.Memory()?.Percent);
    }

    private void OnEnded(Game game, GameSession session)
    {
        try
        {
            Store.Set(game.Id, Store.Of(game.Id) with { Session = session });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Spielzeit nicht gespeichert", error);
        }
        Apply();
    }

    private void Apply()
    {
        var settings = _settings.Current.Gaming;
        var profile = Running is { } game ? Store.Of(game.Id).Profile ?? new GameProfile() : null;
        Kind = profile is not null && GamingMode.Wanted(settings.AutoMode, profile.Mode) ? BoostKind.Gaming : Manual;
        try
        {
            if (Kind != BoostKind.None)
                _mode.Enter(profile?.Plan ?? settings.Plan);
            else if (_mode.IsOn)
                _mode.Leave();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Error("Energiesparplan nicht geändert", error);
        }
        InstalledGames.StayAwake(Kind == BoostKind.Ai && settings.StayAwake, Kind == BoostKind.Gaming && settings.StayAwake);
        Changed?.Invoke();
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is not (null or GamingSettings or ModuleSettings))
            return;
        Refresh();
        if (Kind != BoostKind.None || Running is not null)
            Apply();
    }
}
