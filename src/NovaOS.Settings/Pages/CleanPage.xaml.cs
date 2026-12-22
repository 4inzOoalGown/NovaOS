using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using NovaOS.Core.Cleaning;
using NovaOS.Core.Files;
using NovaOS.Core.Localization;
using NovaOS.Core.Search;
using NovaOS.Native.Changes;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public sealed record LargeFile(string Path, string Name, string Folder, string Size);

public partial class CleanPage
{
    private const int LargeCount = 25;
    private const long LargeSize = 50L << 20;

    private readonly Dictionary<string, (SettingRow Row, NovaSwitch Switch, Button Details)> _rows = [];
    private Dictionary<string, CleanScan> _scans = [];
    private long _bin;
    private CancellationTokenSource? _work;

    public CleanPage()
    {
        InitializeComponent();
        foreach (var area in CleanAreas.All)
            Add(area.Id, area.Suggested);
        Add("bin", false);
        UpdateButton();
        Unloaded += (_, _) => _work?.Cancel();
    }

    private INovaShell Shell => ((SettingsViewModel)DataContext).Shell;

    private void Add(string id, bool on)
    {
        var toggle = new NovaSwitch { IsChecked = on, IsEnabled = false };
        System.Windows.Automation.AutomationProperties.SetName(toggle, Texts.Get($"clean.{id}"));
        toggle.Checked += (_, _) => UpdateButton();
        toggle.Unchecked += (_, _) => UpdateButton();
        var details = new Button { Content = Texts.Get("clean.show"), Margin = new Thickness(0, 0, 14, 0), Visibility = Visibility.Collapsed };
        details.Click += (_, _) =>
        {
            if (id == "bin")
                Shell.Open("shell:RecycleBinFolder");
            else
                ShowFiles(_scans[id]);
        };
        var row = new SettingRow { Icon = id == "bin" ? "trash" : "file", Title = Texts.Get($"clean.{id}"), Description = Texts.Get($"clean.{id}.info"),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { details, toggle } } };
        _rows[id] = (row, toggle, details);
        Rows.Children.Add(row);
    }

    private async void OnScan(object sender, RoutedEventArgs e)
    {
        await ScanAsync();
        Result.Text = "";
    }

    private async Task ScanAsync()
    {
        var work = Begin();
        try
        {
            _scans = await Task.Run(() => CleanAreas.All.ToDictionary(area => area.Id, area => Cleaner.Scan(area, CleanAreas.Personal, DateTime.UtcNow, work.Token)));
            var bin = await Task.Run(CleanAreas.RecycleBin);
            _bin = bin?.Bytes ?? 0;
            foreach (var (id, scan) in _scans)
                ShowSize(id, scan.Files.Count, scan.Size);
            ShowSize("bin", bin?.Items ?? 0, _bin);
        }
        catch (OperationCanceledException)
        {
        }
        End();
    }

    private void ShowSize(string id, long count, long size)
    {
        var (row, toggle, details) = _rows[id];
        row.Title = $"{Texts.Get($"clean.{id}")}  ·  {(count == 0 ? Texts.Get("clean.nothing") : Texts.Format(count == 1 ? "clean.size.one" : "clean.size", count, FileText.Size(size, Texts.Culture)))}";
        toggle.IsEnabled = count > 0;
        details.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private IEnumerable<string> Chosen => _rows.Where(pair => pair.Value.Switch is { IsChecked: true, IsEnabled: true }).Select(pair => pair.Key);

    private long ChosenSize => Chosen.Sum(id => id == "bin" ? _bin : _scans[id].Size);

    private void UpdateButton()
    {
        DeleteButton.IsEnabled = _work is null && Chosen.Any();
        DeleteButton.Content = Chosen.Any() ? Texts.Format("clean.delete.size", FileText.Size(ChosenSize, Texts.Culture)) : Texts.Get("clean.delete");
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        var chosen = Chosen.ToList();
        var list = string.Join("\n", chosen.Select(id => "•  " + _rows[id].Row.Title));
        if (!NovaDialog.Confirm(Texts.Get("clean.confirm"), list + "\n\n" + Texts.Get("clean.confirm.info"), Texts.Get("clean.delete")))
            return;
        var work = Begin();
        Progress.Value = 0;
        Progress.Visibility = Visibility.Visible;
        var progress = new Progress<double>(value => Progress.Value = value);
        var (freed, skipped, binFailed) = (0L, 0, false);
        foreach (var id in chosen.Where(id => id != "bin"))
        {
            var result = await Task.Run(() => Cleaner.Delete(_scans[id], CleanAreas.Personal, progress, work.Token));
            (freed, skipped) = (freed + result.Freed, skipped + result.Skipped);
        }
        if (chosen.Contains("bin") && !work.IsCancellationRequested)
        {
            var owner = Window.GetWindow(this) is { } window ? new WindowInteropHelper(window).Handle : 0;
            var size = _bin;
            if (await Task.Run(() => CleanAreas.EmptyRecycleBin(owner)))
                freed += size;
            else
                binFailed = true;
        }
        End();
        await ScanAsync();
        Result.Text = Texts.Format("clean.done", FileText.Size(freed, Texts.Culture)) + (skipped > 0 ? " " + Texts.Format("clean.kept", skipped) : "") + (binFailed ? " " + Texts.Get("clean.bin.failed") : "");
    }

    private CancellationTokenSource Begin()
    {
        _work = new CancellationTokenSource();
        ScanButton.IsEnabled = LargeButton.IsEnabled = false;
        UpdateButton();
        return _work;
    }

    private void End()
    {
        _work = null;
        ScanButton.IsEnabled = LargeButton.IsEnabled = true;
        Progress.Visibility = Visibility.Collapsed;
        UpdateButton();
    }

    private static void ShowFiles(CleanScan scan)
    {
        var shown = scan.Files.OrderByDescending(file => file.Size).Take(20).Select(file => $"{FileText.Size(file.Size, Texts.Culture)}   {FileSearch.NameOf(file.Path)}");
        NovaDialog.Inform(Texts.Get($"clean.{scan.Area.Id}"), string.Join("\n", shown) + (scan.Files.Count > 20 ? "\n" + Texts.Format("clean.more", scan.Files.Count - 20) : "") + "\n\n" + string.Join("\n", scan.Area.Roots));
    }

    private async void OnLarge(object sender, RoutedEventArgs e)
    {
        var work = Begin();
        try
        {
            var files = await Task.Run(() => Cleaner.Largest(FileFinder.UserFolders(), LargeCount, LargeSize, work.Token));
            Large.ItemsSource = files.Select(file => new LargeFile(file.Path, FileSearch.NameOf(file.Path), FileSearch.FolderOf(file.Path), FileText.Size(file.Size, Texts.Culture))).ToList();
            NoLarge.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
        }
        End();
    }

    private void OnReveal(object sender, RoutedEventArgs e) => Shell.Open(((LargeFile)((FrameworkElement)sender).DataContext).Folder);

    private void OnWindows(object sender, RoutedEventArgs e) => Shell.Open("ms-settings:storagesense");
}
