using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Changes;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Windowing;
using NovaOS.Native.Hardware;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Windows;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Monitor;

public sealed class ProgramRow(ProgramUsage usage, AppService apps, bool counted) : ObservableObject
{
    private ImageSource? _icon;
    private bool _requested;

    public ProgramUsage Usage => usage;
    public string Name => usage.Name;
    public string Count => usage.Processes.Count > 1 ? Texts.Format("usage.processes", usage.Processes.Count) : "";
    public string Memory => $"{(usage.Memory / 1048576.0).ToString("N0", Texts.Culture)} MB";
    public string Used => !counted || usage.Verdict is UsageVerdict.Windows or UsageVerdict.Nova ? "–"
        : usage.Used <= TimeSpan.Zero ? Texts.Get("usage.none")
        : usage.Used.TotalMinutes < 1 ? Texts.Get("usage.short")
        : usage.Used.TotalHours < 1 ? Texts.Format("usage.minutes", (int)usage.Used.TotalMinutes)
        : Texts.Format("usage.hours", (int)usage.Used.TotalHours, usage.Used.Minutes);
    public string Start => usage.IsService ? Texts.Get("usage.start.service") : usage.Startup is not null ? Texts.Get("usage.start.startup") : usage.Parked is not null ? Texts.Get("usage.start.off") : "";
    public string Verdict => Texts.Get(Key);
    public string Info => string.Join(" ", new[]
    {
        Texts.Get(Key + ".info"),
        usage.Verdict != UsageVerdict.Windows && usage.IsService ? Texts.Get("usage.service.info") : null,
        usage.Startup is { } entry && !StartupSwitch.CanSwitch(entry) ? Texts.Get("usage.machine.info") : null,
    }.OfType<string>());
    public bool IsNotable => usage.IsNotable;
    public bool CanSwitch => usage.Verdict != UsageVerdict.Nova && (usage.Parked is not null || (usage.Startup is { } entry && StartupSwitch.CanSwitch(entry)));
    public override string ToString() => $"{Name}, {Memory}, {Verdict}";

    public ImageSource? Icon
    {
        get
        {
            if (!_requested && usage.Path is { } path)
                Load(path);
            return _icon;
        }
    }

    private string Key => usage.Verdict == UsageVerdict.Used ? "usage.isused" : $"usage.{usage.Verdict.ToString().ToLowerInvariant()}";

    private async void Load(string path)
    {
        _requested = true;
        try
        {
            _icon = await apps.PathIconAsync(path, 32);
            Raise(nameof(Icon));
        }
        catch (OperationCanceledException)
        {
        }
    }
}

// Seite „Nutzung“
public partial class MonitorWindow
{
    private static readonly string[] WindowsFolders =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender"),
    ];
    private int _usageRead;

    private async void ReadUsage()
    {
        var read = ++_usageRead;
        CountSwitch.IsChecked = _shell.Settings.Current.Monitor.CountUsage;
        var parked = _shell.System.Startup.Parked.ToArray();
        try
        {
            var (sources, memory) = await Task.Run(() => (Sources(parked), SystemStatus.Memory()));
            if (_closed || read != _usageRead)
                return;
            var log = _shell.Usage.Log;
            var programs = ProgramUsages.Build(sources, log, UsageService.Today);
            var selected = (Programs.SelectedItem as ProgramRow)?.Usage;
            var rows = programs.Select(program => new ProgramRow(program, _shell.Apps, log.Days > 0)).ToList();
            Programs.ItemsSource = rows;
            Programs.SelectedItem = rows.FirstOrDefault(row => selected is not null && row.Name == selected.Name && row.Usage.Path == selected.Path);
            var used = memory is null ? Texts.Get("system.unknown") : Texts.Format("format.used", (memory.Total - memory.Available) / 1073741824.0, memory.Total / 1073741824.0);
            var unused = programs.Where(program => program.Verdict == UsageVerdict.Unused).ToList();
            UsageSummary.Text = unused.Count == 0 ? Texts.Format("usage.summary", used)
                : Texts.Format("usage.check", used, unused.Count, (unused.Sum(program => program.Memory) / 1048576.0).ToString("N0", Texts.Culture));
            ClearButton.IsEnabled = log.Days > 0;
        }
        catch (Exception error)
        {
            Log.Error("Nutzung nicht gelesen", error);
        }
    }

    private static UsageSources Sources(IReadOnlyList<ParkedStartup> parked) => new(
        ProcessReader.ReadPrivate(),
        OpenWindows().Select(window => window.ExePath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase),
        StartupReader.Read(), parked,
        (ServiceReader.Read() ?? []).Where(service => service.ProcessId > 0).Select(service => service.ProcessId).ToHashSet(),
        WindowsFolders, Environment.ProcessPath ?? "");

    private static IEnumerable<WindowInfo> OpenWindows() => WindowList.Snapshot().Where(WindowRules.BelongsInDock);

    private void OnRefreshUsage(object sender, RoutedEventArgs e) => ReadUsage();

    private void OnCount(object sender, RoutedEventArgs e) => _shell.Settings.Current.Monitor.CountUsage = CountSwitch.IsChecked == true;

    private void OnClearUsage(object sender, RoutedEventArgs e)
    {
        if (!NovaDialog.Confirm(Texts.Get("usage.clear"), Texts.Get("usage.clear.info"), Texts.Get("usage.clear")))
            return;
        _shell.Usage.Clear();
        ReadUsage();
    }

    private void OnSelectProgram(object sender, SelectionChangedEventArgs e)
    {
        var row = Programs.SelectedItem as ProgramRow;
        CloseButton.IsEnabled = row?.Usage.CanEnd == true;
        StartupButton.IsEnabled = row?.CanSwitch == true;
        StartupButton.Content = Texts.Get(row?.Usage.Parked is not null ? "usage.on" : "usage.off");
        UsageHint.Text = row?.Info ?? "";
    }

    private void OnProgramStartup(object sender, RoutedEventArgs e)
    {
        if (Programs.SelectedItem is not ProgramRow { CanSwitch: true, Usage: var usage })
            return;
        var done = false;
        if (_shell.System.Try(() => done = usage.Parked is { } parked ? _shell.System.Startup.Enable(parked) : _shell.System.Startup.Disable(usage.Startup!)) && !done)
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("startup.failed"));
        ReadUsage();
    }

    // Erst höflich schließen, dann nachfragen
    private async void OnCloseProgram(object sender, RoutedEventArgs e)
    {
        if (Programs.SelectedItem is not ProgramRow { Usage: { CanEnd: true, Path: { } path } usage })
            return;
        CloseButton.IsEnabled = false;
        var windows = OpenWindows().Where(window => path.Equals(window.ExePath, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var window in windows)
            WindowActions.Close(window.Handle);
        if (windows.Count > 0)
            await Gone(usage, TimeSpan.FromSeconds(4));
        if (_closed)
            return;
        var left = Running(usage);
        if (left.Count > 0 && NovaDialog.Confirm(Texts.Format(windows.Count > 0 ? "usage.force" : "monitor.end.title", usage.Name), Texts.Get("monitor.end.info"), Texts.Get("usage.end")))
        {
            foreach (var process in left)
                ProcessReader.End(process);
            if (!await Gone(usage, TimeSpan.FromSeconds(3)) && !_closed)
                NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("monitor.end.failed"));
        }
        if (!_closed)
            ReadUsage();
    }

    private static List<ProcessSample> Running(ProgramUsage usage)
    {
        var known = usage.Processes.Select(process => (process.Id, process.Started)).ToHashSet();
        return ProcessReader.Read().Where(process => known.Contains((process.Id, process.Started)) && process.Path == usage.Path).ToList();
    }

    private static async Task<bool> Gone(ProgramUsage usage, TimeSpan limit)
    {
        for (var watch = Stopwatch.StartNew(); watch.Elapsed < limit; await Task.Delay(200))
            if (await Task.Run(() => Running(usage).Count) == 0)
                return true;
        return false;
    }
}
