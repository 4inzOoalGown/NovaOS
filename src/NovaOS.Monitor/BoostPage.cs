using System.IO;
using System.Windows;
using System.Windows.Media;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Performance;
using NovaOS.UI.Services;

namespace NovaOS.Monitor;

// Memory null = läuft gerade nicht
public sealed class BoostRow(string path, long? memory, BoostService boost, AppService apps) : ObservableObject
{
    private ImageSource? _icon;
    private bool _requested;

    public string Path => path;
    public string Name { get; } = System.IO.Path.GetFileNameWithoutExtension(path);
    public string Memory => memory is { } bytes ? $"{(bytes / 1048576.0).ToString("N0", Texts.Culture)} MB" : Texts.Get("boost.stopped");
    public string GamingName => Texts.Format("boost.close.gaming", Name);
    public string AiName => Texts.Format("boost.close.ai", Name);
    public bool ForGaming { get => IsChosen(BoostKind.Gaming); set => boost.Choose(BoostKind.Gaming, path, value); }
    public bool ForAi { get => IsChosen(BoostKind.Ai); set => boost.Choose(BoostKind.Ai, path, value); }
    public override string ToString() => $"{Name}, {Memory}";

    public ImageSource? Icon
    {
        get
        {
            if (!_requested)
                Load();
            return _icon;
        }
    }

    private bool IsChosen(BoostKind kind) => Core.Performance.BoostPrograms.IsChosen(boost.Chosen(kind), path);

    private async void Load()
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

// Seite „Leistungsmodus“
public partial class MonitorWindow
{
    private int _boostRead;

    private BoostService Boost => _shell.Boost;

    private async void ReadBoost()
    {
        var read = ++_boostRead;
        BoostOptions.DataContext = _shell.Settings.Current.Boost;
        ShowBoost();
        try
        {
            var sources = await Task.Run(() => ProgramReader.Read([]));
            if (_closed || read != _boostRead)
                return;
            var running = ProgramUsages.Build(sources, _shell.Usage.Log, UsageService.Today)
                .Where(program => program is { CanEnd: true, Path: { } path } && !Boost.IsKept(path)).ToList();
            var stopped = Core.Performance.BoostPrograms.Clean([.. Boost.Chosen(BoostKind.Gaming), .. Boost.Chosen(BoostKind.Ai)])
                .Where(path => !running.Any(program => Core.Performance.BoostPrograms.Same(program.Path!, path)));
            List<BoostRow> rows = [.. running.Select(program => new BoostRow(program.Path!, program.Memory, Boost, _shell.Apps)), .. stopped.Select(path => new BoostRow(path, null, Boost, _shell.Apps))];
            BoostPrograms.ItemsSource = rows;
            BoostHead.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            BoostNone.Visibility = rows.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        catch (Exception error)
        {
            Log.Error("Programme nicht gelesen", error);
        }
    }

    private void ShowBoost()
    {
        var gaming = _shell.Gaming;
        GamingSwitch.IsChecked = gaming.Kind == BoostKind.Gaming;
        GamingSwitch.IsEnabled = gaming.Kind != BoostKind.Gaming || gaming.IsManual;
        AiSwitch.IsChecked = gaming.Manual == BoostKind.Ai;
        BoostState.Text = StateText();
    }

    private string StateText()
    {
        if (Boost.IsBusy)
            return Texts.Get(Boost.Kind == BoostKind.None ? "boost.reopening" : "boost.busy");
        if (Boost.Kind == BoostKind.None)
            return Boost.NotReopened.Count > 0 ? Texts.Format("boost.failed", string.Join(", ", Boost.NotReopened)) : Texts.Get("boost.off");
        if (Boost.Result is not { } result)
            return Texts.Get(Boost.Chosen(Boost.Kind).Count > 0 ? "boost.empty" : "boost.on");
        var lines = new List<string>();
        if (result.Closed.Count > 0)
            lines.Add(Texts.Format("boost.closed", string.Join(", ", result.Closed), (result.Freed / 1048576.0).ToString("N0", Texts.Culture)));
        if (result.Left.Count > 0)
            lines.Add(Texts.Format("boost.left", string.Join(", ", result.Left)));
        if (result is { Before: { } before, After: { } after })
            lines.Add(Texts.Format("boost.measured", before / 1073741824.0, after / 1073741824.0));
        return string.Join(Environment.NewLine, lines);
    }

    private void OnBoostChanged()
    {
        if (_closed || BoostPage.Visibility != Visibility.Visible)
            return;
        ShowBoost();
        if (!Boost.IsBusy)
            ReadBoost();
    }

    private void OnBoostGaming(object sender, RoutedEventArgs e) => Switch(GamingSwitch.IsChecked == true ? BoostKind.Gaming : BoostKind.None);

    private void OnBoostAi(object sender, RoutedEventArgs e) => Switch(AiSwitch.IsChecked == true ? BoostKind.Ai : BoostKind.None);

    private void Switch(BoostKind kind)
    {
        _shell.Gaming.SetManual(kind);
        ShowBoost();
    }

    private void OnRefreshBoost(object sender, RoutedEventArgs e) => ReadBoost();

    private void OnBoostPlan(object sender, RoutedEventArgs e) => _shell.OpenTool(NovaTool.Gaming, "mode");
}
