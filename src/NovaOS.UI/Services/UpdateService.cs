using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Windows.Threading;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Updates;
using NovaOS.Native.Shell;
using NovaOS.Native.Updates;
using NovaOS.UI.Controls;

namespace NovaOS.UI.Services;

public enum ReleaseCheck { None, Newer, Current, Failed }

// Windows Update anzeigen und regeln, Neustart planen, NovaOS-Versionen prüfen
public sealed class UpdateService : IDisposable
{
    private readonly SystemService _system;
    private readonly Func<bool> _isBusy;
    private readonly Action _restart;
    private readonly DispatcherTimer _timer;
    private readonly HttpMessageHandler? _web;
    private bool _asking;

    public UpdateService(SystemService system, Dispatcher dispatcher, Func<bool> isBusy, Action restart, IUpdateSource? source = null, HttpMessageHandler? web = null)
    {
        (_system, _isBusy, _restart, _web) = (system, isBusy, restart, web);
        Source = source ?? new WindowsUpdateAgent();
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(15), DispatcherPriority.Background, (_, _) => CheckPlan(), dispatcher);
        _timer.Stop();
    }

    public IUpdateSource Source { get; }
    public RestartPlan Plan { get; } = new();

    // null = noch nicht gesucht
    public IReadOnlyList<UpdateItem>? Found { get; private set; }
    public UpdateChoice Choice => UpdateRules.Read(_system.Changes.Read);
    public static string Version { get; } = typeof(UpdateService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    public event Action? PlanChanged;

    public async Task<IReadOnlyList<UpdateItem>> SearchAsync() => Found = await Source.SearchAsync();

    // Von NovaOS gesetzte Richtlinien
    public IReadOnlyList<ChangeEntry> OwnRules =>
        _system.Changes.Entries.Where(entry => entry.Key.StartsWith(UpdateRules.MachinePrefix, StringComparison.Ordinal)).ToList();

    // Richtlinien, die nicht von NovaOS stammen
    public bool HasForeignRules => UpdateRules.Names.Any(name => UpdateRules.KeyOf(name) is { } key && _system.Changes.Read(key, name) is not null && OwnRules.All(entry => entry.Name != name));

    public bool Choose(UpdateChoice choice)
    {
        var changes = UpdateRules.Difference(Choice, choice);
        return changes.Count == 0 || _system.Try(() => _system.Changes.Set(changes));
    }

    public bool Undo() => _system.Try(() => _system.Changes.Restore(OwnRules));

    public void PlanRestart(DateTime? time)
    {
        Plan.Set(time);
        _timer.IsEnabled = time is not null;
        Log.Info(time is null ? "Neustartplan entfernt" : $"Neustart geplant: {time:yyyy-MM-dd HH:mm}");
        PlanChanged?.Invoke();
    }

    private void CheckPlan()
    {
        if (_asking)
            return;
        var before = Plan.Time;
        var due = Plan.IsDue(DateTime.Now, _isBusy());
        _timer.IsEnabled = Plan.Time is not null;
        if (Plan.Time != before)
            PlanChanged?.Invoke();
        if (!due)
            return;
        _asking = true;
        var accepted = NovaDialog.ConfirmAfter(Texts.Get("update.restart"), "update.restart.countdown", Texts.Get("update.restart.now"), RestartPlan.Notice);
        _asking = false;
        if (accepted)
            _restart();
    }

    // Nur auf Wunsch des Benutzers
    public async Task<(ReleaseCheck Result, NovaRelease? Release)> CheckNovaAsync()
    {
        try
        {
            using var client = _web is null ? new HttpClient() : new HttpClient(_web, disposeHandler: false);
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NovaOS");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var response = await client.GetAsync(NovaReleases.Address);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return (ReleaseCheck.None, null);
            response.EnsureSuccessStatusCode();
            var newest = NovaReleases.Newest(await response.Content.ReadAsStringAsync());
            return newest is null ? (ReleaseCheck.None, null) : (NovaReleases.IsNewer(newest.Version, Version) ? ReleaseCheck.Newer : ReleaseCheck.Current, newest);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        {
            Log.Error("NovaOS-Versionen nicht abgefragt", error);
            return (ReleaseCheck.Failed, null);
        }
    }

    public void Dispose() => _timer.Stop();
}
