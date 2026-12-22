using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Explorer;

public sealed class ExplorerTab(FolderPane left) : ObservableObject
{
    private bool _isSelected;

    public FolderPane Left { get; } = left;
    public FolderPane? Right { get; set; }
    public FolderPane Active { get; set; } = left;
    public string Title => Active.Title;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    public void RefreshTitle() => Raise(nameof(Title));
}

// Dateimanager mit Tabs und geteilter Ansicht
public partial class ExplorerWindow
{
    private readonly INovaShell _shell;
    private readonly FileOperations _operations = new();
    private readonly PreviewPanel _preview;
    private readonly ObservableCollection<ExplorerTab> _tabs = [];

    public ExplorerWindow(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        _preview = new PreviewPanel(shell.Apps);
        PreviewHost.Child = _preview;
        TabStrip.ItemsSource = _tabs;
        SourceInitialized += (_, _) => _operations.Owner = new WindowInteropHelper(this).Handle;
        _operations.Undo.Changed += ShowUndo;
        _operations.Progress += value => Dispatcher.Invoke(() =>
        {
            Working.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            Progress.Value = value ?? 0;
        });
        shell.Settings.Changed += OnSettingsChanged;
        Closed += (_, _) =>
        {
            shell.Settings.Changed -= OnSettingsChanged;
            foreach (var tab in _tabs)
                Close(tab);
            _operations.Dispose();
        };
        ShowUndo();
        ShowPlaces();
    }

    public IReadOnlyList<ExplorerTab> Tabs => _tabs;
    public ExplorerTab? Current => _tabs.FirstOrDefault(tab => tab.IsSelected);
    public PreviewPanel Preview => _preview;
    public FileOperations Operations => _operations;

    private ExplorerSettings Options => _shell.Settings.Current.Explorer;

    // null = Laufwerke
    public void OpenTab(string? path)
    {
        var tab = new ExplorerTab(NewPane(path ?? ""));
        _tabs.Add(tab);
        Select(tab);
    }

    public void Select(ExplorerTab tab)
    {
        foreach (var other in _tabs)
            other.IsSelected = other == tab;
        if (Options.Split)
            tab.Right ??= NewPane(tab.Left.Folder);
        LeftHost.Content = tab.Left;
        RightHost.Content = Options.Split ? tab.Right : null;
        RightColumn.Width = Options.Split ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        PreviewColumn.Width = new GridLength(Options.Preview ? 280 : 0);
        if (!Options.Split)
            tab.Active = tab.Left;
        Activate(tab, tab.Active);
    }

    private FolderPane NewPane(string path)
    {
        var pane = new FolderPane(_shell, _operations, path);
        pane.Activated += active =>
        {
            if (_tabs.FirstOrDefault(tab => tab.Left == active || tab.Right == active) is { } tab && tab.Active != active)
                Activate(tab, active);
        };
        pane.Navigated += () => _tabs.FirstOrDefault(tab => tab.Active == pane)?.RefreshTitle();
        pane.SelectionChanged += () => ShowPreview();
        pane.TabRequested += OpenTab;
        return pane;
    }

    private void Activate(ExplorerTab tab, FolderPane pane)
    {
        tab.Active = pane;
        tab.Left.MarkActive(Options.Split && pane == tab.Left);
        tab.Right?.MarkActive(Options.Split && pane == tab.Right);
        tab.RefreshTitle();
        ShowPreview();
    }

    private void ShowPreview()
    {
        if (Options.Preview && Current is { } tab)
            _preview.Show(tab.Active.Selection is [var row] ? row : null);
    }

    private void CloseTab(ExplorerTab tab)
    {
        if (_tabs.Count == 1)
        {
            Close();
            return;
        }
        var index = _tabs.IndexOf(tab);
        _tabs.Remove(tab);
        Close(tab);
        if (tab.IsSelected)
            Select(_tabs[Math.Min(index, _tabs.Count - 1)]);
    }

    private static void Close(ExplorerTab tab)
    {
        tab.Left.Dispose();
        tab.Right?.Dispose();
    }

    // Seitenleiste
    private void ShowPlaces()
    {
        Places.Items.Clear();
        Add("display", Texts.Get("desktop.thispc"), "");
        foreach (var (icon, text, folder) in new[]
        {
            ("dock", "place.desktop", Environment.SpecialFolder.DesktopDirectory), ("file", "place.documents", Environment.SpecialFolder.MyDocuments), ("image", "place.pictures", Environment.SpecialFolder.MyPictures),
            ("volume", "place.music", Environment.SpecialFolder.MyMusic), ("window", "place.videos", Environment.SpecialFolder.MyVideos), ("user", "launcher.folder", Environment.SpecialFolder.UserProfile),
        })
            if (Environment.GetFolderPath(folder) is { Length: > 0 } path && Directory.Exists(path))
                Add(icon, Texts.Get(text), path);
        if (FileFinder.DownloadsFolder() is { } downloads && Directory.Exists(downloads))
            Add("down", Texts.Get("place.downloads"), downloads);
        foreach (var path in Options.Favorites.Where(Directory.Exists))
            Add("pin", Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } name ? name : path, path);
        Add("trash", Texts.Get("desktop.recyclebin"), "shell:RecycleBinFolder");
    }

    private void Add(string icon, string text, string path)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new NovaIcon { Kind = icon, Margin = new(0, 0, 12, 0) });
        row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 128 });
        var item = new ListBoxItem { Content = row, Tag = path, ToolTip = path.Length > 0 ? path : null, AllowDrop = Path.IsPathFullyQualified(path) };
        System.Windows.Automation.AutomationProperties.SetName(item, text);
        item.DragOver += (_, e) =>
        {
            e.Effects = DropRule.Of(e, path);
            e.Handled = true;
        };
        item.Drop += (_, e) =>
        {
            var effect = DropRule.Of(e, path);
            e.Handled = true;
            if (effect != DragDropEffects.None && e.Data.GetData(DataFormats.FileDrop) is string[] files)
                Dispatcher.BeginInvoke(() => Current?.Active.DropFiles(files, path, effect == DragDropEffects.Move));
        };
        Places.Items.Add(item);
    }

    private void OpenPlace()
    {
        if (Places.SelectedItem is not ListBoxItem { Tag: string path })
            return;
        Places.SelectedItem = null;
        if (path.StartsWith("shell:", StringComparison.Ordinal))
            _shell.Open(path);
        else
            Current?.Active.Navigate(path);
    }

    private void OnPlace(object sender, MouseButtonEventArgs e) => OpenPlace();

    private void OnPlaceKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            OpenPlace();
    }

    // Tasten
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (Current is not { } tab)
            return;
        var pane = tab.Active;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        e.Handled = true;
        switch (key, Keyboard.Modifiers)
        {
            case (Key.T, ModifierKeys.Control): OpenTab(pane.Folder); break;
            case (Key.W, ModifierKeys.Control): CloseTab(tab); break;
            case (Key.Tab, ModifierKeys.Control): Select(_tabs[(_tabs.IndexOf(tab) + 1) % _tabs.Count]); break;
            case (Key.Tab, ModifierKeys.Control | ModifierKeys.Shift): Select(_tabs[(_tabs.IndexOf(tab) + _tabs.Count - 1) % _tabs.Count]); break;
            case (Key.L, ModifierKeys.Control): pane.EditPath(); break;
            case (Key.F, ModifierKeys.Control): pane.FocusFilter(); break;
            case (Key.F5, ModifierKeys.None): pane.Refresh(); break;
            case (Key.Left, ModifierKeys.Alt): pane.Back(); break;
            case (Key.Right, ModifierKeys.Alt): pane.Forward(); break;
            case (Key.Up, ModifierKeys.Alt): pane.Up(); break;
            case (Key.Z, ModifierKeys.Control) when Keyboard.FocusedElement is not TextBox: OnUndo(sender, e); break;
            default: e.Handled = pane.List.IsKeyboardFocusWithin && pane.HandleKey(key, Keyboard.Modifiers); break;
        }
    }

    private void OnMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.XButton1)
            Current?.Active.Back();
        else if (e.ChangedButton == MouseButton.XButton2)
            Current?.Active.Forward();
    }

    private void OnTab(object sender, MouseButtonEventArgs e) => Select(TabOf(sender));

    private void OnTabDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
            CloseTab(TabOf(sender));
    }

    private void OnCloseTab(object sender, RoutedEventArgs e) => CloseTab(TabOf(sender));

    private void OnNewTab(object sender, RoutedEventArgs e) => OpenTab(Current?.Active.Folder);

    private static ExplorerTab TabOf(object sender) => (ExplorerTab)((FrameworkElement)sender).DataContext;

    private async void OnUndo(object sender, RoutedEventArgs e) => await _operations.UndoAsync();

    private void OnTiles(object sender, RoutedEventArgs e) => Options.Tiles = !Options.Tiles;

    private void OnSplit(object sender, RoutedEventArgs e) => Options.Split = !Options.Split;

    private void OnPreview(object sender, RoutedEventArgs e) => Options.Preview = !Options.Preview;

    private void ShowUndo() => UndoButton.IsEnabled = _operations.Undo.Last is not null;

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is not (null or ExplorerSettings))
            return;
        if (property is null or nameof(ExplorerSettings.Favorites))
            ShowPlaces();
        if ((property is null or nameof(ExplorerSettings.Split) or nameof(ExplorerSettings.Preview)) && Current is { } tab)
            Select(tab);
    }
}
