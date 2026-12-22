using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Files;
using NovaOS.Core.Localization;
using NovaOS.Core.Search;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Explorer;

// Ein Ordner mit Adressleiste und Dateiliste. Leerer Pfad = Laufwerke
public partial class FolderPane : IDisposable
{
    private const int MaxTiles = 1500, MaxFound = 300;

    public static readonly DependencyProperty ModifiedWidthProperty = DependencyProperty.Register(nameof(ModifiedWidth), typeof(GridLength), typeof(FolderPane), new PropertyMetadata(new GridLength(140)));
    public static readonly DependencyProperty TypeWidthProperty = DependencyProperty.Register(nameof(TypeWidth), typeof(GridLength), typeof(FolderPane), new PropertyMetadata(new GridLength(110)));

    private readonly INovaShell _shell;
    private readonly FolderHistory _history = new();
    private readonly DispatcherTimer _debounce;
    private FileSystemWatcher? _watcher;
    private CancellationTokenSource? _search;
    private List<FileEntry> _entries = [];
    private FileColumn _column = FileColumn.Name;
    private bool _descending, _found, _loading, _again;
    private string? _select;
    private Point _pressedAt;
    private FileRow? _pressed;
    private ListBoxItem? _late;

    public FolderPane(INovaShell shell, FileOperations operations, string path)
    {
        _shell = shell;
        Operations = operations;
        InitializeComponent();
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Refresh();
        };
        operations.Finished += Refresh;
        shell.Settings.Changed += OnSettingsChanged;
        Navigate(path);
    }

    public FileOperations Operations { get; }
    public string Folder { get; private set; } = "";
    public string Title => Folder.Length == 0 ? Texts.Get("desktop.thispc") : FileText.Crumbs(Folder)[^1].Name;
    public IReadOnlyList<FileRow> Selection => List.SelectedItems.Cast<FileRow>().ToList();
    public bool IsLoading => _loading;

    public GridLength ModifiedWidth { get => (GridLength)GetValue(ModifiedWidthProperty); set => SetValue(ModifiedWidthProperty, value); }
    public GridLength TypeWidth { get => (GridLength)GetValue(TypeWidthProperty); set => SetValue(TypeWidthProperty, value); }

    public event Action<FolderPane>? Activated;
    public event Action? Navigated;
    public event Action? SelectionChanged;
    public event Action<string>? TabRequested;

    private ExplorerSettings Options => _shell.Settings.Current.Explorer;
    private IReadOnlyList<string> Paths => Selection.Where(row => !row.IsDrive).Select(row => row.Path).ToList();

    public void MarkActive(bool active) =>
        Frame.SetResourceReference(BorderBrushProperty, active ? "Nova.AccentText" : "Nova.Border");

    public void Navigate(string path, bool remember = true)
    {
        if (path.Length > 0 && !Directory.Exists(path))
        {
            NovaDialog.Inform(Texts.Get("shell.openfailed"), path);
            return;
        }
        var from = Folder;
        Folder = path;
        if (remember)
            _history.Add(path);
        if (path.Length == 0 || from.StartsWith(path, StringComparison.OrdinalIgnoreCase))
            _select ??= from;
        StopSearch();
        Filter.Text = "";
        ShowCrumbs();
        BackButton.IsEnabled = _history.CanGoBack;
        ForwardButton.IsEnabled = _history.CanGoForward;
        UpButton.IsEnabled = path.Length > 0;
        Watch();
        List.ItemsSource = null;
        Refresh();
        Navigated?.Invoke();
    }

    // Schmale Ansicht: weniger Spalten und nur das Ende des Pfads
    private void OnSize(object sender, SizeChangedEventArgs e)
    {
        ModifiedWidth = new GridLength(ActualWidth < 420 ? 0 : 140);
        TypeWidth = new GridLength(ActualWidth < 560 ? 0 : 110);
        Filter.Width = ActualWidth < 560 ? 92 : 190;
        ShowCrumbs();
    }

    private void ShowCrumbs()
    {
        var crumbs = FileText.Crumbs(Folder).Select(crumb => KeyValuePair.Create(crumb.Name, crumb.Path)).Prepend(KeyValuePair.Create(Texts.Get("desktop.thispc"), "")).ToList();
        var room = ActualWidth - Filter.Width - 170;
        var length = 0.0;
        var shown = 0;
        while (shown < crumbs.Count && (length += crumbs[^(shown + 1)].Key.Length * 7.6 + 15) < room)
            shown++;
        shown = Math.Max(1, shown);
        Crumbs.ItemsSource = crumbs.TakeLast(shown).ToList();
    }

    public void Up()
    {
        if (Folder.Length > 0)
            Navigate(Path.GetDirectoryName(Folder) ?? "");
    }

    public void Back()
    {
        if (_history.Back() is { } path)
            Navigate(path, remember: false);
    }

    public void Forward()
    {
        if (_history.Forward() is { } path)
            Navigate(path, remember: false);
    }

    public async void Refresh()
    {
        if (_found)
            return;
        if (_loading)
        {
            _again = true;
            return;
        }
        _loading = true;
        try
        {
            do
            {
                _again = false;
                var (folder, hidden) = (Folder, Options.ShowHidden);
                var entries = await Task.Run(() => folder.Length == 0 ? Drives() : FileList.Read(folder, hidden));
                if (folder != Folder)
                {
                    _again = true;
                    continue;
                }
                _entries = entries ?? [];
                Show(entries is null ? "explorer.unreadable" : "explorer.empty");
            }
            while (_again);
        }
        finally
        {
            _loading = false;
        }
    }

    public void EditPath()
    {
        Address.Text = Folder;
        Address.Visibility = Visibility.Visible;
        CrumbBar.Visibility = Visibility.Hidden;
        Address.Focus();
        Address.SelectAll();
    }

    public void FocusFilter() => Filter.Focus();

    public void Dispose()
    {
        StopSearch();
        _debounce.Stop();
        _watcher?.Dispose();
        Operations.Finished -= Refresh;
        _shell.Settings.Changed -= OnSettingsChanged;
    }

    // true = Taste verarbeitet
    public bool HandleKey(Key key, ModifierKeys modifiers)
    {
        if (Keyboard.FocusedElement is TextBox)
            return false;
        switch (key, modifiers)
        {
            case (Key.Enter, ModifierKeys.None): OpenSelection(); break;
            case (Key.Back, ModifierKeys.None): Up(); break;
            case (Key.F2, ModifierKeys.None): Rename(); break;
            case (Key.Delete, ModifierKeys.None): Recycle(); break;
            case (Key.C, ModifierKeys.Control): Copy(cut: false); break;
            case (Key.X, ModifierKeys.Control): Copy(cut: true); break;
            case (Key.V, ModifierKeys.Control): Paste(); break;
            case (Key.A, ModifierKeys.Control): List.SelectAll(); break;
            case (Key.N, ModifierKeys.Control | ModifierKeys.Shift): NewFolder(); break;
            default: return false;
        }
        return true;
    }

    public async void DropFiles(IReadOnlyList<string> files, string folder, bool move) => await Operations.TransferAsync(files, folder, move);

    private static List<FileEntry> Drives() => DriveInfo.GetDrives().Select(ReadDrive).OfType<FileEntry>().ToList();

    // null = nicht bereit, gesperrt oder gerade entfernt
    private static FileEntry? ReadDrive(DriveInfo drive)
    {
        try
        {
            return !drive.IsReady ? null : new FileEntry(drive.Name, $"{(drive.VolumeLabel is { Length: > 0 } label ? label : Texts.Get("system.disk"))} ({drive.Name.TrimEnd('\\')})  ·  "
                + Texts.Format("explorer.free", FileText.Size(drive.AvailableFreeSpace, Texts.Culture), FileText.Size(drive.TotalSize, Texts.Culture)), true, 0, default);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Show(string empty)
    {
        var chosen = Selection.Select(row => row.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (_select is not null)
            chosen = [_select];
        var known = (List.ItemsSource as List<FileRow> ?? []).ToDictionary(row => row.Path, StringComparer.OrdinalIgnoreCase);
        var ordered = _found ? _entries : FileList.Arrange(_entries, Filter.Text, _column, _descending);
        var rows = ordered.Select(entry => known.TryGetValue(entry.Path, out var row) && row.Entry == entry ? row : new FileRow(entry, _shell.Apps, Folder.Length == 0, _found)).ToList();

        var tiles = Options.Tiles && !_found && rows.Count <= MaxTiles;
        Header.Visibility = tiles || Folder.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        List.ItemTemplate = (DataTemplate)FindResource(tiles ? "Tile" : "Row");
        var panel = (ItemsPanelTemplate)FindResource(tiles ? "TilePanel" : "ListPanel");
        if (List.ItemsPanel != panel)
            List.ItemsPanel = panel;
        ScrollViewer.SetCanContentScroll(List, !tiles);

        var offset = Scroller?.VerticalOffset;
        List.ItemsSource = rows;
        foreach (var row in rows.Where(row => chosen.Contains(row.Path)))
            List.SelectedItems.Add(row);
        if (_select is not null && List.SelectedItem is { } item)
            List.ScrollIntoView(item);
        else if (offset is { } value)
            Scroller?.ScrollToVerticalOffset(value);
        _select = null;
        Message.Text = rows.Count > 0 ? "" : Texts.Get(Filter.Text.Length > 0 ? "search.nothing" : empty);
        ShowStatus();
    }

    private ScrollViewer? Scroller => VisualTreeHelper.GetChildrenCount(List) > 0 ? VisualTreeHelper.GetChild(List, 0) as ScrollViewer : null;

    private void ShowStatus()
    {
        var selected = Selection;
        var text = Texts.Format(_found ? "explorer.found" : "explorer.count", List.Items.Count);
        if (selected.Count > 0)
            text += "  ·  " + Texts.Format("explorer.selected", selected.Count) + (selected.All(row => row.IsFolder) ? "" : "  ·  " + FileText.Size(selected.Sum(row => row.Entry.Size), Texts.Culture));
        Status.Text = text;
    }

    private void Watch()
    {
        _watcher?.Dispose();
        _watcher = null;
        if (Folder.Length == 0)
            return;
        try
        {
            var watcher = new FileSystemWatcher(Folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
            void OnChange(object sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
            {
                if (_watcher == watcher)
                    _debounce.Start();
            });
            watcher.Created += OnChange;
            watcher.Deleted += OnChange;
            watcher.Renamed += OnChange;
            watcher.Changed += OnChange;
            watcher.Error += OnChange;
            _watcher = watcher;
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException)
        {
            Log.Error($"Ordner nicht überwacht: {Folder}", error);
        }
    }

    // Aktionen
    private void OpenSelection()
    {
        var rows = Selection;
        if (rows is [{ IsFolder: true } only])
            Navigate(only.Path);
        else
            foreach (var row in rows.Take(10))
                if (row.IsFolder)
                    TabRequested?.Invoke(row.Path);
                else
                    _shell.Open(row.Path);
    }

    private void Copy(bool cut)
    {
        if (Paths is { Count: > 0 } paths)
            NovaClipboard.SetFiles(paths, cut);
    }

    private async void Paste()
    {
        if (Folder.Length > 0 && !_found)
            await Operations.PasteAsync(Folder);
    }

    private async void Recycle()
    {
        if (Paths is { Count: > 0 } paths)
            await Operations.RecycleAsync(paths);
    }

    private async void Rename()
    {
        if (Selection is not [{ IsDrive: false } row] || NovaDialog.Ask(Texts.Get("common.rename"), row.Name, Texts.Get("common.save"), row.Name, 255) is not { } name)
            return;
        _select = Path.Combine(Path.GetDirectoryName(row.Path)!, name.Trim());
        await Operations.RenameAsync(row.Path, name.Trim());
    }

    private void NewFolder()
    {
        if (Folder.Length > 0 && !_found && Operations.CreateFolder(Folder) is { } path)
            _select = path;
    }

    private void OnMenu(object sender, ContextMenuEventArgs e)
    {
        var menu = ((FrameworkElement)sender).ContextMenu!;
        menu.Items.Clear();
        var rows = Selection;
        var files = Paths;
        if (rows.Count > 0)
        {
            menu.Add("external", Texts.Get("common.open"), OpenSelection, gesture: "Enter");
            if (rows is [{ IsFolder: true } folder])
            {
                menu.Add("plus", Texts.Get("explorer.newtab"), () => TabRequested?.Invoke(folder.Path));
                var favorite = Options.Favorites.Contains(folder.Path, StringComparer.OrdinalIgnoreCase);
                menu.Add(favorite ? "unpin" : "pin", Texts.Get(favorite ? "explorer.unfavorite" : "explorer.favorite"), () => Options.Favorites = favorite
                    ? Options.Favorites.Where(path => !path.Equals(folder.Path, StringComparison.OrdinalIgnoreCase)).ToList() : [.. Options.Favorites, folder.Path]);
            }
            else if (rows is [{ IsFolder: false } file])
                menu.Add("apps", Texts.Get("explorer.openwith"), () => ShellActions.Open(file.Path, "openas"));
            if (files.Count > 0)
            {
                menu.AddSeparator();
                menu.Add("cut", Texts.Get("common.cut"), () => Copy(cut: true), gesture: Texts.Get("key.ctrl") + "+X");
                menu.Add("copy", Texts.Get("common.copy"), () => Copy(cut: false), gesture: Texts.Get("key.ctrl") + "+C");
                menu.Add("edit", Texts.Get("common.rename"), Rename, files.Count == 1, "F2");
                menu.Add("trash", Texts.Get("common.recycle"), Recycle, gesture: Texts.Get("key.del"));
                menu.AddSeparator();
                var parent = Path.GetDirectoryName(files[0])!;
                menu.Add("backup", Texts.Get("explorer.pack"), async () => await Operations.PackAsync(files, parent));
                if (rows is [{ IsFolder: false, Entry.Extension: ".zip" } zip])
                    menu.Add("folder", Texts.Get("explorer.unpack"), async () => await Operations.UnpackAsync(zip.Path, parent));
            }
            menu.AddSeparator();
            if (_found)
                menu.Add("folder", Texts.Get("common.location"), () =>
                {
                    _select = rows[0].Path;
                    Navigate(Path.GetDirectoryName(rows[0].Path)!);
                });
            menu.Add("copy", Texts.Get("common.copypath"), () => NovaClipboard.SetText(string.Join(Environment.NewLine, rows.Select(row => row.Path))));
            if (rows.Count == 1)
                menu.Add("info", Texts.Get("common.properties"), () => ShellActions.ShowProperties(rows[0].Path));
            return;
        }
        if (Folder.Length > 0 && !_found)
        {
            menu.Add("folder", Texts.Get("desktop.newfolder"), NewFolder);
            menu.Add("file", Texts.Get("common.paste"), Paste, NovaClipboard.HasFiles, Texts.Get("key.ctrl") + "+V");
            menu.AddSeparator();
        }
        menu.Add("restart", Texts.Get("desktop.refresh"), Refresh, gesture: "F5");
        menu.Add(null, Texts.Get("explorer.hidden"), () => Options.ShowHidden = !Options.ShowHidden, check: Options.ShowHidden);
        if (Folder.Length > 0)
            menu.Add("info", Texts.Get("common.properties"), () => ShellActions.ShowProperties(Folder));
    }

    // Maus
    private void OnItemOpen(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            OpenSelection();
        e.Handled = true;
    }

    private void OnItemDown(object sender, MouseButtonEventArgs e)
    {
        var item = (ListBoxItem)sender;
        _pressed = (FileRow)item.DataContext;
        _pressedAt = e.GetPosition(this);
        _late = item.IsSelected && Keyboard.Modifiers == ModifierKeys.None && List.SelectedItems.Count > 1 && e.ClickCount == 1 ? item : null;
        if (_late is not null)
            e.Handled = true;
    }

    private void OnItemUp(object sender, MouseButtonEventArgs e)
    {
        if (_late is { } item)
        {
            List.SelectedItems.Clear();
            item.IsSelected = true;
        }
        (_pressed, _late) = (null, null);
    }

    private void OnItemRight(object sender, MouseButtonEventArgs e)
    {
        var item = (ListBoxItem)sender;
        if (!item.IsSelected)
        {
            List.SelectedItems.Clear();
            item.IsSelected = true;
        }
        item.Focus();
        e.Handled = true;
    }

    private void OnItemMove(object sender, MouseEventArgs e)
    {
        if (_pressed is null || e.LeftButton != MouseButtonState.Pressed)
            return;
        var moved = e.GetPosition(this) - _pressedAt;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        (_pressed, _late) = (null, null);
        if (Paths is { Count: > 0 } paths)
            DragDrop.DoDragDrop(List, new DataObject(DataFormats.FileDrop, paths.ToArray()), DragDropEffects.Copy | DragDropEffects.Move);
    }

    private void OnEmptyDown(object sender, MouseButtonEventArgs e)
    {
        List.SelectedItems.Clear();
        List.Focus();
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = EffectOf(e, TargetOf(e));
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var target = TargetOf(e);
        var effect = EffectOf(e, target);
        e.Effects = DragDropEffects.None;
        if (effect != DragDropEffects.None && e.Data.GetData(DataFormats.FileDrop) is string[] files)
            Dispatcher.BeginInvoke(() => DropFiles(files, target!, effect == DragDropEffects.Move));
    }

    private string? TargetOf(DragEventArgs e) => (e.OriginalSource as FrameworkElement)?.DataContext is FileRow { IsFolder: true } row ? row.Path : Folder.Length > 0 && !_found ? Folder : null;

    private static DragDropEffects EffectOf(DragEventArgs e, string? target) => DropRule.Of(e, target);

    // Adresse, Filter, Sortierung
    private void OnBack(object sender, RoutedEventArgs e) => Back();

    private void OnForward(object sender, RoutedEventArgs e) => Forward();

    private void OnUp(object sender, RoutedEventArgs e) => Up();

    private void OnCrumb(object sender, RoutedEventArgs e) => Navigate(((KeyValuePair<string, string>)((FrameworkElement)sender).DataContext).Value);

    private void OnEditPath(object sender, MouseButtonEventArgs e)
    {
        EditPath();
        e.Handled = true;
    }

    private void OnAddressKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
            return;
        var path = Environment.ExpandEnvironmentVariables(Address.Text.Trim().Trim('"'));
        List.Focus();
        CloseAddress();
        e.Handled = true;
        if (e.Key == Key.Escape || path.Length == 0)
            return;
        if (File.Exists(path))
        {
            _select = path;
            path = Path.GetDirectoryName(path)!;
        }
        Navigate(path is [_, ':'] ? path + "\\" : path);
    }

    private void OnAddressLeft(object sender, KeyboardFocusChangedEventArgs e) => CloseAddress();

    private void CloseAddress() => (Address.Visibility, CrumbBar.Visibility) = (Visibility.Collapsed, Visibility.Visible);

    private void OnFilter(object sender, TextChangedEventArgs e)
    {
        if (_found)
        {
            StopSearch();
            Refresh();
        }
        else if (!_loading)
            Show("explorer.empty");
    }

    private async void OnFilterKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Filter.Text = "";
            List.Focus();
            e.Handled = true;
        }
        if (e.Key != Key.Enter || Folder.Length == 0 || Filter.Text.Trim().Length < 2)
            return;
        e.Handled = true;
        StopSearch();
        var search = _search = new CancellationTokenSource();
        var (query, folder) = (Filter.Text, Folder);
        Status.Text = Texts.Get("search.files.pending");
        try
        {
            var hits = await Task.Run(() => FileSearch.Scan(query, [folder], search.Token, MaxFound, 500000, 40)
                .Select(hit => FileList.Create(hit.IsFolder ? new DirectoryInfo(hit.Path) : new FileInfo(hit.Path))).ToList(), search.Token);
            if (search.IsCancellationRequested)
                return;
            (_found, _entries) = (true, hits);
            Show("search.nothing");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Dateisuche fehlgeschlagen", error);
        }
    }

    private void StopSearch()
    {
        _search?.Cancel();
        _search = null;
        _found = false;
    }

    private void OnSort(object sender, RoutedEventArgs e)
    {
        var column = Enum.Parse<FileColumn>((string)((FrameworkElement)sender).Tag);
        _descending = column == _column ? !_descending : column is FileColumn.Modified or FileColumn.Size;
        _column = column;
        Show("explorer.empty");
    }

    private void OnSelection(object sender, SelectionChangedEventArgs e)
    {
        ShowStatus();
        SelectionChanged?.Invoke();
    }

    private void OnTouched(object sender, MouseButtonEventArgs e) => Activated?.Invoke(this);

    private void OnFocused(object sender, KeyboardFocusChangedEventArgs e) => Activated?.Invoke(this);

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null || property is nameof(ExplorerSettings.ShowHidden) or nameof(ExplorerSettings.Tiles))
            Refresh();
    }
}

public static class DropRule
{
    // Gleiches Laufwerk verschieben, sonst kopieren
    public static DragDropEffects Of(DragEventArgs e, string? target)
    {
        if (target is null || e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files || files.Contains(target, StringComparer.OrdinalIgnoreCase))
            return DragDropEffects.None;
        var copy = e.KeyStates.HasFlag(DragDropKeyStates.ControlKey)
            || (!e.KeyStates.HasFlag(DragDropKeyStates.ShiftKey) && !string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(target), StringComparison.OrdinalIgnoreCase));
        var wanted = copy ? DragDropEffects.Copy : DragDropEffects.Move;
        return e.AllowedEffects.HasFlag(wanted) ? wanted : e.AllowedEffects & DragDropEffects.Copy;
    }
}
