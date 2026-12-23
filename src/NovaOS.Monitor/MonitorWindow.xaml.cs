using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Search;
using NovaOS.Native.Hardware;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Monitor;

public partial class MonitorWindow
{
    private const double SmallestRate = 1 << 20;
    private static readonly (string Id, string Icon)[] Pages = [("processes", "apps"), ("usage", "clock"), ("boost", "gamepad"), ("performance", "cpu"), ("startup", "power"), ("services", "settings")];

    private readonly INovaShell _shell;
    private readonly ObservableCollection<ProcessRow> _rows = [];
    private readonly DispatcherTimer _timer;
    private readonly PerformanceReader _performance = new();
    private readonly SystemStatus _system = new();
    private readonly ChartCard _cpu, _memory, _disk, _network, _gpu;
    private IReadOnlyList<ProcessSample> _samples = [];
    private List<ProcessUsage> _usage = [];
    private List<ServiceEntry>? _services;
    private (long Received, long Sent)? _traffic;
    private long _sampled;
    private ProcessColumn _column = ProcessColumn.Cpu;
    private bool _descending = true, _busy, _closed;

    private sealed record Reading(List<ProcessSample> Processes, double? Cpu, MemoryUsage? Memory, double? DiskRead, double? DiskWrite, double? Gpu,
        (long Received, long Sent)? Traffic, long Time);

    public MonitorWindow(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        Processes.ItemsSource = _rows;
        foreach (var (id, icon) in Pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new NovaIcon { Kind = icon, Margin = new(0, 0, 14, 0) });
            row.Children.Add(new TextBlock { Text = Texts.Get($"monitor.{id}"), VerticalAlignment = VerticalAlignment.Center });
            var item = new ListBoxItem { Content = row, Tag = id };
            System.Windows.Automation.AutomationProperties.SetName(item, Texts.Get($"monitor.{id}"));
            Navigation.Items.Add(item);
        }
        Charts.Children.Add(_cpu = new ChartCard(Texts.Get("system.cpu")));
        Charts.Children.Add(_memory = new ChartCard(Texts.Get("system.memory")));
        Charts.Children.Add(_disk = new ChartCard(Texts.Get("monitor.disk")));
        Charts.Children.Add(_network = new ChartCard(Texts.Get("set.network")));
        Charts.Children.Add(_gpu = new ChartCard(Texts.Get("system.graphics")));
        shell.Boost.Changed += OnBoostChanged;
        ShowPage(null);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => Measure();
        _timer.Start();
        Closed += (_, _) =>
        {
            _closed = true;
            _timer.Stop();
            _shell.Boost.Changed -= OnBoostChanged;
            if (!_busy)
                _performance.Dispose();
        };
        Measure();
    }

    public void ShowPage(string? id)
    {
        var index = Array.FindIndex(Pages, page => page.Id == id);
        if (index >= 0 || Navigation.SelectedIndex < 0)
            Navigation.SelectedIndex = Math.Max(0, index);
    }

    private void OnPage(object sender, SelectionChangedEventArgs e)
    {
        var id = (Navigation.SelectedItem as ListBoxItem)?.Tag as string;
        FrameworkElement[] pages = [ProcessPage, UsagePage, BoostPage, PerformancePage, StartupPage, ServicePage];
        for (var index = 0; index < pages.Length; index++)
            pages[index].Visibility = Pages[index].Id == id ? Visibility.Visible : Visibility.Collapsed;
        if (id == "usage")
            ReadUsage();
        else if (id == "boost")
            ReadBoost();
        else if (id == "startup")
            ReadStartup();
        else if (id == "services")
            ReadServices();
    }

    private async void Measure()
    {
        if (_busy || WindowState == WindowState.Minimized)
            return;
        _busy = true;
        try
        {
            var reading = await Task.Run(() =>
            {
                _performance.Collect();
                return new Reading(ProcessReader.Read(), _system.CpuPercent(), SystemStatus.Memory(), _performance.DiskRead, _performance.DiskWrite, _performance.Gpu,
                    SystemStatus.Traffic(), Stopwatch.GetTimestamp());
            });
            if (!_closed)
                Apply(reading);
        }
        catch (Exception error)
        {
            Log.Error("Messwerte nicht gelesen", error);
        }
        finally
        {
            _busy = false;
            if (_closed)
                _performance.Dispose();
        }
    }

    private void Apply(Reading reading)
    {
        var elapsed = _sampled == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(_sampled, reading.Time);
        _usage = ProcessTable.Compare(_samples, reading.Processes, elapsed, Environment.ProcessorCount);
        ShowProcesses();

        var missing = Texts.Get("system.unknown");
        string Percent(double? value) => value is { } number ? Texts.Format("format.percent", Math.Round(number)) : missing;
        _cpu.Add(reading.Cpu, Percent(reading.Cpu));
        _memory.Add(reading.Memory?.Percent, reading.Memory is { } memory
            ? Texts.Format("format.used", (memory.Total - memory.Available) / 1073741824.0, memory.Total / 1073741824.0) : missing);
        _gpu.Add(reading.Gpu, Percent(reading.Gpu));
        double? disk = reading.DiskRead + reading.DiskWrite;
        _disk.Add(disk, disk is null ? missing : Texts.Format("monitor.readwrite", Rate(reading.DiskRead), Rate(reading.DiskWrite)), SmallestRate);
        double? received = null, sent = null;
        if (elapsed > TimeSpan.Zero && reading.Traffic is { } now && _traffic is { } last && now.Received >= last.Received && now.Sent >= last.Sent)
            (received, sent) = ((now.Received - last.Received) / elapsed.TotalSeconds, (now.Sent - last.Sent) / elapsed.TotalSeconds);
        _network.Add(received + sent, received is null ? missing : $"↓ {Rate(received)}   ↑ {Rate(sent)}", SmallestRate);
        (_samples, _traffic, _sampled) = (reading.Processes, reading.Traffic, reading.Time);
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        Summary.Text = Texts.Format("monitor.summary", _samples.Count, _samples.Sum(process => process.Threads), $"{(int)uptime.TotalDays}:{uptime:hh\\:mm}");
    }

    private static string Rate(double? value) => ByteRate.Format(value ?? 0, Texts.Culture);

    // Prozesse
    private void ShowProcesses()
    {
        var wanted = ProcessTable.Arrange(_usage, Filter.Text, _column, _descending);
        var selected = Processes.SelectedItem as ProcessRow;
        var known = _rows.ToDictionary(row => (row.Id, row.Process.Started, row.Name));
        var keep = wanted.Select(item => (item.Process.Id, item.Process.Started, item.Process.Name)).ToHashSet();
        for (var index = _rows.Count - 1; index >= 0; index--)
            if (!keep.Contains((_rows[index].Id, _rows[index].Process.Started, _rows[index].Name)))
                _rows.RemoveAt(index);
        for (var index = 0; index < wanted.Count; index++)
        {
            var item = wanted[index];
            if (known.TryGetValue((item.Process.Id, item.Process.Started, item.Process.Name), out var row))
            {
                row.Update(item);
                if (_rows[index] != row)
                    _rows.Move(_rows.IndexOf(row), index);
            }
            else
                _rows.Insert(index, new ProcessRow(item, _shell.Apps));
        }
        if (selected is not null && Processes.SelectedItem != selected && _rows.Contains(selected))
            Processes.SelectedItem = selected;
    }

    private void OnFilter(object sender, TextChangedEventArgs e) => ShowProcesses();

    private void OnSort(object sender, RoutedEventArgs e)
    {
        var column = Enum.Parse<ProcessColumn>((string)((FrameworkElement)sender).Tag);
        _descending = column == _column ? !_descending : column is not (ProcessColumn.Name or ProcessColumn.Id);
        _column = column;
        ShowProcesses();
    }

    private void OnSelect(object sender, SelectionChangedEventArgs e)
    {
        var row = Processes.SelectedItem as ProcessRow;
        EndButton.IsEnabled = row?.CanEnd == true;
        RevealButton.IsEnabled = row?.Process.Path is not null;
        Hint.Text = row is { CanEnd: false } ? Texts.Get("monitor.protected") : row?.Process.Path ?? "";
    }

    private void OnProcessKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && EndButton.IsEnabled)
            OnEnd(sender, e);
    }

    private void OnEnd(object sender, RoutedEventArgs e)
    {
        if (Processes.SelectedItem is not ProcessRow { CanEnd: true } row
            || !NovaDialog.Confirm(Texts.Format("monitor.end.title", row.Name), Texts.Get("monitor.end.info"), Texts.Get("monitor.end")))
            return;
        if (!ProcessReader.End(row.Process))
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("monitor.end.failed"));
        Measure();
    }

    private void OnReveal(object sender, RoutedEventArgs e)
    {
        if ((Processes.SelectedItem as ProcessRow)?.Process.Path is { } path)
            ShellActions.Reveal(path);
    }

    // Autostart
    private async void ReadStartup()
    {
        var entries = await Task.Run(StartupReader.Read);
        var parked = _shell.System.Startup.Parked.Select(item => new StartupRow(new StartupEntry(item.Name, item.Value?.Data ?? item.File ?? "", item.Source), item));
        var rows = entries.Select(entry => new StartupRow(entry)).Concat(parked).OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        Startup.ItemsSource = rows;
        NoStartup.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSwitchStartup(object sender, RoutedEventArgs e)
    {
        var row = (StartupRow)((FrameworkElement)sender).DataContext;
        var done = false;
        if (_shell.System.Try(() => done = row.Parked is { } parked ? _shell.System.Startup.Enable(parked) : _shell.System.Startup.Disable(row.Entry)) && !done)
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("startup.failed"));
        ReadStartup();
    }

    private void OnStartupSettings(object sender, RoutedEventArgs e) => _shell.Open("ms-settings:startupapps");

    // Dienste
    private async void ReadServices()
    {
        _services = await Task.Run(ServiceReader.Read);
        ShowServices();
    }

    private void ShowServices()
    {
        var selected = (Services.SelectedItem as ServiceRow)?.Name;
        var filter = TextMatch.Normalize(ServiceFilter.Text).Trim();
        var rows = (_services ?? []).Where(service => filter.Length == 0 || TextMatch.Normalize(service.Title).Contains(filter) || TextMatch.Normalize(service.Name).Contains(filter))
            .Select(service => new ServiceRow(service)).ToList();
        Services.ItemsSource = rows;
        Services.SelectedItem = rows.FirstOrDefault(row => row.Name == selected);
        if (Services.SelectedItem is null)
            ServiceHint.Text = Texts.Get(_services is null ? "service.unreadable" : "service.info");
    }

    private void OnServiceFilter(object sender, TextChangedEventArgs e) => ShowServices();

    private void OnSelectService(object sender, SelectionChangedEventArgs e)
    {
        var row = Services.SelectedItem as ServiceRow;
        (StopButton.IsEnabled, StartButton.IsEnabled) = (row?.CanStop == true, row?.CanStart == true);
        ServiceHint.Text = Texts.Get(row is { IsProtected: true } ? "service.protected" : "service.info");
    }

    private void OnStartService(object sender, RoutedEventArgs e) => Control(start: true);

    private void OnStopService(object sender, RoutedEventArgs e) => Control(start: false);

    private async void Control(bool start)
    {
        if (Services.SelectedItem is not ServiceRow row)
            return;
        if (!start && !NovaDialog.Confirm(Texts.Format("service.stop.title", row.Title), Texts.Get("service.stop.info"), Texts.Get("service.stop")))
            return;
        if (!await ServiceReader.ControlAsync(row.Name, start))
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("service.failed"));
        await Task.Delay(600);
        ReadServices();
    }
}
