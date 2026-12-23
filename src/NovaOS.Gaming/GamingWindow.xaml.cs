using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Gaming;
using NovaOS.Core.Localization;
using NovaOS.Core.Performance;
using NovaOS.Core.Settings;
using NovaOS.Native.Changes;
using NovaOS.Native.Gaming;
using NovaOS.Native.Hardware;
using NovaOS.Native.Monitoring;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Gaming;

public sealed record GamingView(GamingSettings Settings, string ModeText);

public partial class GamingWindow
{
    private const string All = "all", Favorites = "favorites", Hidden = "hidden";
    private static readonly (string Id, string Icon)[] Pages = [("library", "gamepad"), ("performance", "cpu"), ("mode", "settings")];

    private readonly INovaShell _shell;
    private readonly DispatcherTimer _measure, _pad;
    private readonly PerformanceReader _performance = new();
    private readonly SystemStatus _system = new();
    private readonly Gamepad _gamepad = new();
    private readonly PadInput _input = new();
    private readonly ChartCard _cpu, _gpu, _memory;
    private string _source = All;
    private bool _busy, _closed;

    public GamingWindow(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        foreach (var (id, icon) in Pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new NovaIcon { Kind = icon, Margin = new(0, 0, 14, 0) });
            row.Children.Add(new TextBlock { Text = Texts.Get($"gaming.{id}"), VerticalAlignment = VerticalAlignment.Center });
            var item = new ListBoxItem { Content = row, Tag = id };
            AutomationProperties.SetName(item, Texts.Get($"gaming.{id}"));
            Navigation.Items.Add(item);
        }
        Charts.Children.Add(_cpu = new ChartCard(Texts.Get("system.cpu")));
        Charts.Children.Add(_gpu = new ChartCard(Texts.Get("system.graphics")));
        Charts.Children.Add(_memory = new ChartCard(Texts.Get("system.memory")));
        _measure = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _measure.Tick += (_, _) => Measure();
        _pad = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
        _pad.Tick += (_, _) => ReadPad();
        Activated += (_, _) =>
        {
            _input.Reset();
            _pad.Start();
        };
        Deactivated += (_, _) => _pad.Stop();
        Closed += (_, _) =>
        {
            _closed = true;
            _measure.Stop();
            _pad.Stop();
            Gaming.Changed -= ShowAll;
            if (!_busy)
                _performance.Dispose();
        };
        Gaming.Changed += ShowAll;
        ShowPage(null);
        ShowAll();
        _ = Gaming.ReloadAsync();
    }

    private GamingService Gaming => _shell.Gaming;

    public void ShowPage(string? id)
    {
        var index = Array.FindIndex(Pages, page => page.Id == id);
        if (index >= 0 || Navigation.SelectedIndex < 0)
            Navigation.SelectedIndex = Math.Max(0, index);
    }

    private void OnPage(object sender, SelectionChangedEventArgs e)
    {
        var id = (Navigation.SelectedItem as ListBoxItem)?.Tag as string;
        FrameworkElement[] pages = [LibraryPage, PerformancePage, ModePage];
        for (var index = 0; index < pages.Length; index++)
            pages[index].Visibility = Pages[index].Id == id ? Visibility.Visible : Visibility.Collapsed;
        _measure.IsEnabled = id == "performance";
        if (id == "performance")
            Measure();
    }

    private void ShowAll()
    {
        ShowSources();
        ShowTiles();
        ShowSessions();
        ShowMode();
    }

    // Bibliothek
    private void ShowSources()
    {
        var present = Gaming.Games.Select(game => game.Source).Distinct().Order().ToList();
        List<(string Id, string Text)> choices = [(All, Texts.Get("gaming.all")), (Favorites, Texts.Get("gaming.favorites")), .. present.Select(source => (source.ToString(), GameTexts.Source(source)))];
        if (Gaming.Games.Any(game => Gaming.Store.Of(game.Id).Hidden))
            choices.Add((Hidden, Texts.Get("gaming.hidden")));
        if (choices.All(choice => choice.Id != _source))
            _source = All;
        Sources.Children.Clear();
        foreach (var (id, text) in choices)
            Sources.Children.Add(Choice(text, "Source", id == _source, () =>
            {
                _source = id;
                ShowTiles();
            }));
    }

    private void ShowTiles()
    {
        var selected = (Tiles.SelectedItem as GameTile)?.Game.Id;
        GameSource? source = Enum.TryParse<GameSource>(_source, out var parsed) ? parsed : null;
        var games = GameList.Arrange(Gaming.Games, Gaming.Store.Of, source, _source == Favorites, _source == Hidden, Filter.Text);
        var tiles = games.Select(game => new GameTile(game, Gaming, _shell.Apps)).ToList();
        Tiles.ItemsSource = tiles;
        Tiles.SelectedItem = tiles.FirstOrDefault(tile => tile.Game.Id == selected);
        Empty.Visibility = tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = Texts.Get(Gaming.Games.Count == 0 ? "gaming.empty" : "gaming.nomatch");
        EmptyInfo.Visibility = Gaming.Games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowDetails();
    }

    private void OnFilter(object sender, TextChangedEventArgs e) => ShowTiles();

    private void OnSelect(object sender, SelectionChangedEventArgs e) => ShowDetails();

    private void OnTile(object sender, MouseButtonEventArgs e)
    {
        if (Tiles.SelectedItem is GameTile tile && (e.OriginalSource as FrameworkElement)?.DataContext == tile)
            Play(tile.Game);
    }

    private void OnTileKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Tiles.SelectedItem is GameTile tile)
        {
            e.Handled = true;
            Play(tile.Game);
        }
    }

    private void ShowDetails()
    {
        DetailsBody.Children.Clear();
        Details.Visibility = Tiles.SelectedItem is GameTile ? Visibility.Visible : Visibility.Collapsed;
        if (Tiles.SelectedItem is not GameTile { Game: var game, Data: var data, IsRunning: var running })
            return;
        var profile = data.Profile ?? new GameProfile();
        AddText(game.Name, "Nova.Subtitle", new(0), wrap: true);
        AddText(GameTexts.Source(game.Source), "Nova.Caption", new(0, 2, 0, 14));
        AddButton(Texts.Get(running ? "gaming.running" : "gaming.play"), () => Play(game), "Nova.AccentButton").IsEnabled = !running;
        AddButton(Texts.Get(data.Favorite ? "gaming.unfavorite" : "gaming.favorite"), () => Gaming.SetData(game.Id, data with { Favorite = !data.Favorite }));

        AddFact("gaming.time", GameList.Time(game, data) is { } time ? GameTexts.Duration(time) : Texts.Get("gaming.time.none"), 12);
        if (GameList.Last(game, data) is { } last)
            AddFact("gaming.last", last.ToLocalTime().ToString("d", Texts.Culture));
        if (game.Folder is null && !game.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            AddText(Texts.Get("gaming.time.unknown"), "Nova.Caption", new(0, 6, 0, 0), wrap: true);

        AddText(Texts.Get("gaming.profile"), "Nova.Subtitle", new(0, 18, 0, 8));
        AddText(Texts.Get("gaming.mode"), "Nova.Caption", new(0, 0, 0, 4));
        AddChoices("Mode", Enum.GetValues<ModeChoice>().Select(choice => (Texts.Get($"gaming.mode.{choice.ToString().ToLowerInvariant()}"), profile.Mode == choice, (Action)(() => SetProfile(game, profile with { Mode = choice })))));
        var plans = PowerPlans.List();
        if (plans.Count > 0)
        {
            AddText(Texts.Get("energy.plan"), "Nova.Caption", new(0, 10, 0, 4));
            AddChoices("ProfilePlan", plans.Select(plan => (plan.Name, profile.Plan == plan.Id.ToString(), (Action)(() => SetProfile(game, profile with { Plan = plan.Id.ToString() }))))
                .Prepend((Texts.Get("gaming.mode.default"), profile.Plan is null, () => SetProfile(game, profile with { Plan = null }))));
        }
        AddText(Texts.Get("gaming.companion"), "Nova.Caption", new(0, 10, 0, 4), wrap: true);
        if (profile.Companion is { } companion)
            AddText(Path.GetFileName(companion), "Nova.Body", new(0, 0, 0, 4));
        AddButton(Texts.Get(profile.Companion is null ? "gaming.companion.choose" : "gaming.companion.remove"), () =>
        {
            if (profile.Companion is not null)
                SetProfile(game, profile with { Companion = null });
            else if (PickProgram() is { } path)
                SetProfile(game, profile with { Companion = path });
        });

        AddText(Texts.Get("gaming.manage"), "Nova.Subtitle", new(0, 18, 0, 8));
        if ((game.Folder ?? Path.GetDirectoryName(game.Target)) is { Length: > 0 } folder)
            AddButton(Texts.Get("common.location"), () => _shell.Open(folder));
        if (game.Source == GameSource.Own)
        {
            AddButton(Texts.Get("gaming.rename"), () =>
            {
                if (NovaDialog.Ask(Texts.Get("gaming.rename"), Texts.Get("gaming.rename.info"), Texts.Get("gaming.rename"), game.Name, 80) is { } name)
                    Change(() => Gaming.Store.Rename(game.Id, name));
            });
            AddButton(Texts.Get("gaming.remove"), () =>
            {
                if (NovaDialog.Confirm(Texts.Get("gaming.remove"), Texts.Format("gaming.remove.info", game.Name), Texts.Get("gaming.remove")))
                    Change(() => Gaming.Store.Remove(game.Id));
            });
        }
        else
            AddButton(Texts.Get(data.Hidden ? "gaming.unhide" : "gaming.hide"), () => Gaming.SetData(game.Id, data with { Hidden = !data.Hidden }));
    }

    private void SetProfile(Game game, GameProfile profile) =>
        Gaming.SetData(game.Id, Gaming.Store.Of(game.Id) with { Profile = profile == new GameProfile() ? null : profile });

    private void Change(Action action)
    {
        if (_shell.System.Try(action))
            Gaming.Refresh();
    }

    private void Play(Game game)
    {
        if (Gaming.Running?.Id != game.Id && !Gaming.Start(game))
            NovaDialog.Inform(Texts.Get("shell.openfailed"), game.Name);
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (PickProgram() is not { } path)
            return;
        var name = NovaDialog.Ask(Texts.Get("gaming.add"), Texts.Get("gaming.rename.info"), Texts.Get("gaming.add"), Path.GetFileNameWithoutExtension(path), 80);
        if (string.IsNullOrWhiteSpace(name))
            return;
        string? added = null;
        Change(() => added = Gaming.Store.Add(name, path));
        if (added is null)
            NovaDialog.Inform(Texts.Get("gaming.add"), Texts.Get("gaming.add.known"));
        else
            Tiles.SelectedItem = Tiles.Items.Cast<GameTile>().FirstOrDefault(tile => tile.Game.Id == added);
    }

    private string? PickProgram()
    {
        var dialog = new OpenFileDialog { Filter = $"{Texts.Get("gaming.programs")}|*.exe;*.lnk;*.url", DereferenceLinks = false };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    // Bausteine der Detailansicht
    private TextBlock AddText(string text, string style, Thickness margin, bool wrap = false)
    {
        var block = new TextBlock { Text = text, Margin = margin };
        block.SetResourceReference(StyleProperty, style);
        if (wrap)
            (block.TextWrapping, block.TextTrimming) = (TextWrapping.Wrap, TextTrimming.None);
        DetailsBody.Children.Add(block);
        return block;
    }

    private Button AddButton(string text, Action action, string style = "Nova.Button")
    {
        var button = new Button { Content = text, Margin = new(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Stretch };
        button.SetResourceReference(StyleProperty, style);
        button.Click += (_, _) => action();
        DetailsBody.Children.Add(button);
        return button;
    }

    private void AddFact(string key, string value, double top = 4)
    {
        var label = new TextBlock { Text = Texts.Get(key) };
        label.SetResourceReference(StyleProperty, "Nova.Caption");
        var text = new TextBlock { Text = value, FontSize = 13 };
        text.SetResourceReference(StyleProperty, "Nova.Body");
        DockPanel.SetDock(text, Dock.Right);
        DetailsBody.Children.Add(new DockPanel { Margin = new(0, top, 0, 0), Children = { text, label } });
    }

    private void AddChoices(string group, IEnumerable<(string Text, bool IsOn, Action Action)> choices)
    {
        var panel = new StackPanel();
        foreach (var (text, isOn, action) in choices)
            panel.Children.Add(Choice(text, group, isOn, action));
        var frame = new Border { Child = panel };
        frame.SetResourceReference(StyleProperty, "Nova.Segments");
        DetailsBody.Children.Add(frame);
    }

    private static RadioButton Choice(string text, string group, bool isOn, Action action)
    {
        var choice = new RadioButton { Content = text, GroupName = group, IsChecked = isOn };
        choice.SetResourceReference(StyleProperty, "Nova.Segment");
        choice.Click += (_, _) => action();
        return choice;
    }

    // Leistung
    private async void Measure()
    {
        if (_busy || WindowState == WindowState.Minimized)
            return;
        _busy = true;
        try
        {
            var (cpu, gpu, memory) = await Task.Run(() =>
            {
                _performance.Collect();
                return (_system.CpuPercent(), _performance.Gpu, SystemStatus.Memory());
            });
            if (_closed)
                return;
            var missing = Texts.Get("system.unknown");
            _cpu.Add(cpu, Percent(cpu, missing));
            _gpu.Add(gpu, Percent(gpu, missing));
            _memory.Add(memory?.Percent, memory is null ? missing : Texts.Format("format.used", (memory.Total - memory.Available) / 1073741824.0, memory.Total / 1073741824.0));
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

    private void ShowSessions()
    {
        Sessions.Children.Clear();
        var rounds = Gaming.Games.Select(game => (Game: game, Gaming.Store.Of(game.Id).Session)).Where(item => item.Session is not null).OrderByDescending(item => item.Session!.Start).Take(10).ToList();
        foreach (var (game, session) in rounds)
        {
            var values = Texts.Format("gaming.session", Percent(session!.Cpu, "–"), Percent(session.Gpu, "–"), Percent(session.Memory, "–"));
            Sessions.Children.Add(new SettingRow { Icon = "clock", Title = game.Name, Description = $"{session.Start.ToLocalTime().ToString("g", Texts.Culture)}  ·  {GameTexts.Duration(TimeSpan.FromSeconds(session.Seconds))}  ·  {values}" });
        }
        if (rounds.Count == 0)
        {
            var none = new TextBlock { Text = Texts.Get("gaming.sessions.none"), Margin = new(2, 0, 0, 0) };
            none.SetResourceReference(StyleProperty, "Nova.Body");
            Sessions.Children.Add(none);
        }
    }

    private static string Percent(double? value, string missing) => value is { } number ? Texts.Format("format.percent", Math.Round(number)) : missing;

    // Gaming-Modus
    private void ShowMode()
    {
        var settings = _shell.Settings.Current.Gaming;
        ModeSwitch.IsChecked = Gaming.IsModeOn;
        ModeSwitch.IsEnabled = !Gaming.IsModeOn || Gaming.IsManual;
        ModePage.DataContext = new GamingView(settings, !Gaming.IsModeOn ? Texts.Get("gaming.mode.isoff")
            : Gaming.Running is { } game && !Gaming.IsManual ? Texts.Format("gaming.mode.ison.game", game.Name) : Texts.Get("gaming.mode.ison"));
        Plans.Children.Clear();
        Plans.Children.Add(Choice(Texts.Get("gaming.plan.keep"), "GamingPlan", settings.Plan.Length == 0, () => settings.Plan = ""));
        foreach (var plan in PowerPlans.List())
            Plans.Children.Add(Choice(plan.Name, "GamingPlan", settings.Plan == plan.Id.ToString(), () => settings.Plan = plan.Id.ToString()));
    }

    private void OnMode(object sender, RoutedEventArgs e) => Gaming.SetManual(ModeSwitch.IsChecked == true ? BoostKind.Gaming : BoostKind.None);

    private void OnPrograms(object sender, RoutedEventArgs e) => _shell.OpenTool(NovaTool.Monitor, "boost");

    private void OnWindows(object sender, RoutedEventArgs e) => _shell.Open((string)((FrameworkElement)sender).Tag);

    // Controller
    private void ReadPad()
    {
        var now = Environment.TickCount64;
        var state = _gamepad.Read(now);
        PadHint.Visibility = _gamepad.IsConnected ? Visibility.Visible : Visibility.Collapsed;
        if (state is not var (buttons, x, y))
            return;
        foreach (var action in _input.Update(buttons, x, y, now))
            Run(action);
    }

    public void Run(PadAction action)
    {
        var tile = Tiles.SelectedItem as GameTile;
        switch (action)
        {
            case PadAction.Previous or PadAction.Next:
                Navigation.SelectedIndex = (Navigation.SelectedIndex + (action == PadAction.Next ? 1 : Pages.Length - 1)) % Pages.Length;
                break;
            case PadAction.Favorite when LibraryPage.IsVisible && tile is not null:
                Gaming.SetData(tile.Game.Id, tile.Data with { Favorite = !tile.Data.Favorite });
                FocusTile();
                break;
            case PadAction.Cancel:
                FocusTile();
                break;
            case PadAction.Accept:
                Accept();
                break;
            case PadAction.Up or PadAction.Down or PadAction.Left or PadAction.Right:
                Move(action switch { PadAction.Up => FocusNavigationDirection.Up, PadAction.Down => FocusNavigationDirection.Down, PadAction.Left => FocusNavigationDirection.Left, _ => FocusNavigationDirection.Right });
                break;
        }
    }

    private void Accept()
    {
        switch (FocusManager.GetFocusedElement(this))
        {
            case ListBoxItem { DataContext: GameTile tile }:
                Play(tile.Game);
                break;
            case System.Windows.Controls.Primitives.ButtonBase { IsEnabled: true } button:
                if (ActionOf(button) is { } invoke)
                    invoke();
                break;
            default:
                FocusTile();
                break;
        }
    }

    private static Action? ActionOf(UIElement element)
    {
        var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(element);
        return peer?.GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke) is System.Windows.Automation.Provider.IInvokeProvider button ? button.Invoke
            : peer?.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle) is System.Windows.Automation.Provider.IToggleProvider toggle ? toggle.Toggle
            : peer?.GetPattern(System.Windows.Automation.Peers.PatternInterface.SelectionItem) is System.Windows.Automation.Provider.ISelectionItemProvider choice ? choice.Select : null;
    }

    private void Move(FocusNavigationDirection direction)
    {
        if (FocusManager.GetFocusedElement(this) is not FrameworkElement focused || focused == this || !focused.MoveFocus(new TraversalRequest(direction)))
        {
            if (LibraryPage.IsVisible && !Tiles.IsKeyboardFocusWithin)
                FocusTile();
        }
        if (FocusManager.GetFocusedElement(this) is ListBoxItem { DataContext: GameTile tile })
            Tiles.SelectedItem = tile;
        (FocusManager.GetFocusedElement(this) as FrameworkElement)?.BringIntoView();
    }

    private void FocusTile()
    {
        if (!LibraryPage.IsVisible || Tiles.Items.Count == 0)
            return;
        if (Tiles.SelectedIndex < 0)
            Tiles.SelectedIndex = 0;
        Tiles.UpdateLayout();
        (Tiles.ItemContainerGenerator.ContainerFromItem(Tiles.SelectedItem) as ListBoxItem)?.Focus();
    }
}
