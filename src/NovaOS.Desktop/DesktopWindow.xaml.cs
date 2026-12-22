using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using NovaOS.Core.Appearance;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Core.Time;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Desktop;

public partial class DesktopWindow
{
    private const string MoveFormat = "NovaOS.DesktopItems", DropEffectFormat = "Preferred DropEffect";
    private const double IconMargin = 12;

    public static readonly DependencyProperty IconSizeProperty = Register(nameof(IconSize), 48.0);
    public static readonly DependencyProperty CellWidthProperty = Register(nameof(CellWidth), 98.0);
    public static readonly DependencyProperty CellHeightProperty = Register(nameof(CellHeight), 106.0);
    public static readonly DependencyProperty LabelBrushProperty = Register<Brush>(nameof(LabelBrush), Brushes.White);
    public static readonly DependencyProperty LabelBackProperty = Register<Brush>(nameof(LabelBack), Brushes.Transparent);

    private readonly INovaShell _shell;
    private readonly DesktopFiles? _files;
    private MonitorInfo _monitor;
    private PixelRect _area;
    private nint _handle;
    private DesktopGrid _grid = new(1, 1, 1, 1);
    private Point? _bandStart;
    private Point _dragStart;
    private DesktopItem? _pressed;
    private bool _selectOnRelease;
    private HashSet<GridCell> _covered = [];
    private FrameworkElement? _widget;
    private Point _widgetStart, _widgetOrigin;
    private bool _widgetMoved;
    private DateOnly _calendarDay;
    private (string Wallpaper, int Width, bool Dark)? _picture;
    private double _textScale;

    public DesktopWindow(INovaShell shell, MonitorInfo monitor, DesktopFiles? files)
    {
        _shell = shell;
        _monitor = monitor;
        _area = monitor.WorkArea;
        _files = files;
        InitializeComponent();
        DataContext = shell;
        Icons.ItemsSource = files?.Items;
        if (files is not null)
            files.Changed += LayoutIcons;
        shell.Settings.Changed += OnSettingsChanged;
        ThemeManager.Changed += OnThemeChanged;
        Texts.Changed += RefreshNames;
        shell.Status.PropertyChanged += OnStatusChanged;
        Closed += OnClosed;
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
    }

    public double IconSize { get => (double)GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }
    public double CellWidth { get => (double)GetValue(CellWidthProperty); set => SetValue(CellWidthProperty, value); }
    public double CellHeight { get => (double)GetValue(CellHeightProperty); set => SetValue(CellHeightProperty, value); }
    public Brush LabelBrush { get => (Brush)GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }
    public Brush LabelBack { get => (Brush)GetValue(LabelBackProperty); set => SetValue(LabelBackProperty, value); }

    public MonitorInfo Monitor => _monitor;

    private DesktopSettings Options => _shell.Settings.Current.Desktop;
    private IEnumerable<DesktopItem> Selection => Icons.SelectedItems.Cast<DesktopItem>();

    // area = freie Fläche neben Taskleiste und Dock
    public void MoveToMonitor(MonitorInfo monitor, PixelRect area)
    {
        if (monitor == _monitor && area == _area)
            return;
        var resized = monitor.Bounds != _monitor.Bounds;
        _monitor = monitor;
        _area = area;
        Place();
        if (resized)
            LoadPicture();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        WindowPlacement.HideFromSwitcher(_handle, activatable: true);
        WindowPlacement.MarkNotFullscreen(_handle);
        HwndSource.FromHwnd(_handle)!.AddHook(OnMessage);
        Place();
        WindowPlacement.SendToBottom(_handle);
        ApplyOptions();
        LoadPicture();
    }

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WindowPlacement.WindowPosChanging)
            WindowPlacement.KeepAtBottom(lParam);
        return 0;
    }

    private void Place()
    {
        if (_handle == 0)
            return;
        WindowPlacement.Move(_handle, _monitor.Bounds);
        var (bounds, work, scale) = (_monitor.Bounds, _area, _monitor.Scale);
        Area.Margin = new Thickness((work.Left - bounds.Left) / scale, (work.Top - bounds.Top) / scale, 0, 0);
        Area.Width = work.Width / scale;
        Area.Height = work.Height / scale;
        LayoutWidgets();
    }

    private void ApplyOptions()
    {
        var options = Options;
        (IconSize, CellWidth, CellHeight) = options.IconSize switch
        {
            Core.Settings.IconSize.Small => (32.0, 86.0, 88.0),
            Core.Settings.IconSize.Large => (72.0, 122.0, 132.0),
            _ => (48.0, 98.0, 106.0),
        };
        _textScale = ThemeManager.TextScale;
        (CellWidth, CellHeight) = (Math.Ceiling(CellWidth * _textScale), Math.Ceiling(CellHeight * _textScale));
        var pixels = DockLayout.Scale(IconSize * _textScale, Math.Max(_monitor.Scale, 1.5));
        if (_files is not null && _files.IconPixels != pixels)
        {
            _files.IconPixels = pixels;
            _files.ReloadIcons();
        }
        Icons.Visibility = options.ShowIcons && _files is not null ? Visibility.Visible : Visibility.Collapsed;
        Show(Clock, options.ShowClock);
        Show(Status, options.ShowStatus);
        Show(Calendar, options.ShowCalendar);
        Show(Network, options.ShowNetwork);
        Show(Notes, options.ShowNotes);
        NotesBox.DataContext = options;
        if (options.ShowCalendar)
            ShowCalendar(force: true);
        LayoutWidgets();
    }

    // Nur auf dem Hauptbildschirm
    private void Show(FrameworkElement widget, bool wanted) =>
        widget.Visibility = wanted && _monitor.IsPrimary ? Visibility.Visible : Visibility.Collapsed;

    private IEnumerable<FrameworkElement> ShownWidgets => WidgetLayer.Children.OfType<FrameworkElement>().Where(widget => widget.Visibility == Visibility.Visible);

    // Widgets anordnen
    private void LayoutWidgets()
    {
        if (_handle == 0 || double.IsNaN(Area.Width))
            return;
        var widgets = ShownWidgets.ToList();
        foreach (var widget in widgets)
            widget.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var places = WidgetLayout.Arrange(Area.Width, Area.Height,
            widgets.Select(widget => ((string)widget.Tag, widget.DesiredSize.Width, widget.DesiredSize.Height)).ToList(), Options.WidgetPlaces);
        foreach (var widget in widgets)
        {
            Canvas.SetLeft(widget, places[(string)widget.Tag].X);
            Canvas.SetTop(widget, places[(string)widget.Tag].Y);
        }
        LayoutIcons();
    }

    private void ShowCalendar(bool force = false)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (!force && today == _calendarDay)
            return;
        _calendarDay = today;
        var format = Texts.Culture.DateTimeFormat;
        MonthName.Text = today.ToString("MMMM yyyy", Texts.Culture);
        Weekdays.ItemsSource = Enumerable.Range(0, 7).Select(day => format.AbbreviatedDayNames[((int)format.FirstDayOfWeek + day) % 7]).ToList();
        Days.ItemsSource = MonthGrid.Build(today.Year, today.Month, format.FirstDayOfWeek, today);
    }

    private void OnStatusChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StatusService.Date) or "" && Calendar.Visibility == Visibility.Visible)
            ShowCalendar(force: e.PropertyName == "");
    }

    private void OnWidgetSize(object sender, SizeChangedEventArgs e)
    {
        if (_widget is null)
            LayoutWidgets();
    }

    private void OnWidgetDown(object sender, MouseButtonEventArgs e)
    {
        // Textfeld nicht ziehen
        for (var source = e.OriginalSource as DependencyObject; source is not null && source != sender; source = VisualTreeHelper.GetParent(source))
            if (source is TextBox)
                return;
        Activate();
        _widget = (FrameworkElement)sender;
        _widgetStart = e.GetPosition(WidgetLayer);
        _widgetOrigin = new Point(Canvas.GetLeft(_widget), Canvas.GetTop(_widget));
        _widgetMoved = false;
        _widget.CaptureMouse();
        e.Handled = true;
    }

    private void OnWidgetMove(object sender, MouseEventArgs e)
    {
        if (_widget != sender || !_widget.IsMouseCaptured)
            return;
        var moved = e.GetPosition(WidgetLayer) - _widgetStart;
        if (!_widgetMoved && Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        _widgetMoved = true;
        var (x, y) = WidgetLayout.Clamp(Area.Width, Area.Height, _widgetOrigin.X + moved.X, _widgetOrigin.Y + moved.Y, _widget.DesiredSize.Width, _widget.DesiredSize.Height);
        Canvas.SetLeft(_widget, x);
        Canvas.SetTop(_widget, y);
    }

    private void OnWidgetUp(object sender, MouseButtonEventArgs e)
    {
        if (_widget != sender)
            return;
        var widget = _widget;
        _widget = null;
        widget.ReleaseMouseCapture();
        e.Handled = true;
        if (_widgetMoved)
            Options.SetWidgetPlace((string)widget.Tag, WidgetLayout.PlaceOf(Area.Width, Canvas.GetLeft(widget), Canvas.GetTop(widget), widget.DesiredSize.Width));
    }

    private void OnWidgetMenu(object sender, ContextMenuEventArgs e)
    {
        var widget = (FrameworkElement)sender;
        var name = (string)widget.Tag;
        var menu = widget.ContextMenu!;
        menu.Items.Clear();
        Activate();
        menu.Add("close", Texts.Get("widget.hide"), () =>
        {
            switch (name)
            {
                case "clock": Options.ShowClock = false; break;
                case "status": Options.ShowStatus = false; break;
                case "calendar": Options.ShowCalendar = false; break;
                case "network": Options.ShowNetwork = false; break;
                default: Options.ShowNotes = false; break;
            }
        });
        menu.Add("restart", Texts.Get("widget.reset"), () => Options.SetWidgetPlace(name, null), Options.WidgetPlaces.ContainsKey(name));
        menu.AddSeparator();
        menu.Add("settings", Texts.Get("widget.settings"), () => _shell.OpenSettings("desktop"));
    }

    // Hintergrund und Schriftfarbe
    private void LoadPicture()
    {
        if (ThemeManager.Current.IsContrast)
        {
            _picture = null;
            Picture.Source = null;
            LabelBrush = ThemeManager.ToBrush(ThemeManager.Current.Text);
            LabelBack = ThemeManager.ToBrush(ThemeManager.Current.Background);
            return;
        }
        var wallpaper = Options.WallpaperFor(_monitor.Id);
        ShowPicture(wallpaper, _monitor.Bounds.Width, wallpaper == DesktopSettings.WallpaperAuto && ThemeManager.Current.IsDark);
        var custom = !DesktopSettings.IsBuiltIn(wallpaper);
        var light = wallpaper == DesktopSettings.WallpaperDay
            || (wallpaper is DesktopSettings.WallpaperAuto or DesktopSettings.WallpaperPlain && !ThemeManager.Current.IsDark);
        LabelBrush = ThemeManager.ToBrush(NovaColor.Parse(light ? "#0F172A" : "#F8FAFC"));
        LabelBack = custom ? ThemeManager.ToBrush(NovaColor.Parse("#090C14").WithAlpha(0.5)) : Brushes.Transparent;
    }

    // Im Hintergrund dekodieren, das bisherige Bild bleibt bis dahin stehen
    private async void ShowPicture(string wallpaper, int width, bool dark)
    {
        var wanted = (wallpaper, width, dark);
        if (_picture == wanted)
            return;
        _picture = wanted;
        var picture = await Task.Run(() => Wallpapers.Load(wallpaper, width, dark));
        if (_picture == wanted)
            Picture.Source = picture;
    }

    private void OnThemeChanged()
    {
        LoadPicture();
        if (_handle != 0 && _textScale != ThemeManager.TextScale)
            ApplyOptions();
    }

    private void LayoutIcons()
    {
        if (_files is null || _handle == 0)
            return;
        _grid = new DesktopGrid(Math.Max(1, Area.Width - 2 * IconMargin), Math.Max(1, Area.Height - 2 * IconMargin), CellWidth, CellHeight);
        _covered = _grid.Covered(ShownWidgets.Select(widget =>
            (Canvas.GetLeft(widget) - IconMargin, Canvas.GetTop(widget) - IconMargin, widget.DesiredSize.Width, widget.DesiredSize.Height)));
        var cells = _grid.Arrange(_files.Items.Select(item => item.Path), Options.AutoArrange ? null : Options.IconCells, _covered);
        foreach (var item in _files.Items)
            MoveItem(item, cells[item.Path]);
    }

    private void MoveItem(DesktopItem item, GridCell cell)
    {
        item.Cell = cell;
        (item.X, item.Y) = _grid.Position(cell);
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is not (null or DesktopSettings) || property == nameof(DesktopSettings.Notes))
            return;
        var picture = property is nameof(DesktopSettings.Wallpaper) or nameof(DesktopSettings.Wallpapers);
        if (property is null || picture)
            LoadPicture();
        if (!picture)
            ApplyOptions();
    }

    private void RefreshNames()
    {
        foreach (var item in _files?.Items ?? [])
            item.RefreshName();
    }

    // Auswahl mit der Maus
    private void OnItemDown(object sender, MouseButtonEventArgs e)
    {
        var item = ItemOf(sender);
        if (item.IsRenaming)
            return;
        Activate();
        _pressed = item;
        _dragStart = e.GetPosition(this);
        _selectOnRelease = ((ListBoxItem)sender).IsSelected && Keyboard.Modifiers == ModifierKeys.None;
        // Mehrfachauswahl beim Ziehen behalten
        if (_selectOnRelease && e.ClickCount == 1)
            e.Handled = true;
    }

    private void OnItemUp(object sender, MouseButtonEventArgs e)
    {
        if (_pressed is not null && _selectOnRelease)
        {
            Icons.SelectedItems.Clear();
            Icons.SelectedItem = _pressed;
            (Icons.ItemContainerGenerator.ContainerFromItem(_pressed) as ListBoxItem)?.Focus();
        }
        _pressed = null;
    }

    private void OnItemRightDown(object sender, MouseButtonEventArgs e)
    {
        Activate();
        var container = (ListBoxItem)sender;
        if (!container.IsSelected)
        {
            Icons.SelectedItems.Clear();
            container.IsSelected = true;
        }
        container.Focus();
        e.Handled = true;
    }

    private void OnItemMove(object sender, MouseEventArgs e)
    {
        if (_pressed is null || e.LeftButton != MouseButtonState.Pressed)
            return;
        var moved = e.GetPosition(this) - _dragStart;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        var items = Selection.ToArray();
        if (items.Length == 0)
            items = [_pressed];
        _pressed = null;
        var data = new DataObject();
        data.SetData(MoveFormat, string.Join('\n', items.Select(item => item.Path)));
        var files = items.Where(item => item.IsFile).Select(item => item.Path).ToArray();
        if (files.Length > 0)
            data.SetData(DataFormats.FileDrop, files);
        DragDrop.DoDragDrop(Icons, data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
    }

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || ItemOf(sender).IsRenaming)
            return;
        e.Handled = true;
        _pressed = null;
        Open(ItemOf(sender));
    }

    private void OnBandStart(object sender, MouseButtonEventArgs e)
    {
        Activate();
        Icons.Focus();
        if (Keyboard.Modifiers == ModifierKeys.None)
            Icons.SelectedItems.Clear();
        if (!Icons.IsVisible)
            return;
        _bandStart = e.GetPosition(Area);
        ((UIElement)sender).CaptureMouse();
    }

    private void OnBandMove(object sender, MouseEventArgs e)
    {
        if (_bandStart is not { } start)
            return;
        var band = new Rect(start, e.GetPosition(Area));
        Canvas.SetLeft(Band, band.X);
        Canvas.SetTop(Band, band.Y);
        Band.Width = band.Width;
        Band.Height = band.Height;
        Band.Visibility = Visibility.Visible;
        foreach (var item in _files!.Items)
        {
            var hit = band.IntersectsWith(new Rect(item.X + IconMargin + 12, item.Y + IconMargin + 8, CellWidth - 24, CellHeight - 24));
            if (Icons.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem container && (hit || Keyboard.Modifiers == ModifierKeys.None))
                container.IsSelected = hit;
        }
    }

    private void OnBandEnd(object sender, MouseButtonEventArgs e)
    {
        _bandStart = null;
        Band.Visibility = Visibility.Collapsed;
        ((UIElement)sender).ReleaseMouseCapture();
    }

    // Ziehen und Ablegen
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
        if (effect == DragDropEffects.None)
            return;
        var own = DraggedItems(e);
        if (target is null && own is not null)
        {
            Reposition(own, e.GetPosition(this) - _dragStart);
            return;
        }
        var files = e.Data.GetData(DataFormats.FileDrop) as string[] ?? [];
        // Erst nach dem Ablegen ausführen
        Dispatcher.BeginInvoke(() =>
        {
            if (target?.Kind == DesktopItemKind.RecycleBin)
                ShellActions.Recycle(_handle, files);
            else if (effect == DragDropEffects.Copy)
                ShellActions.Copy(_handle, files, target?.Path ?? _files!.UserFolder);
            else
                ShellActions.Move(_handle, files, target?.Path ?? _files!.UserFolder);
            _files?.Refresh();
        });
    }

    private void Reposition(string[] keys, Vector moved)
    {
        if (Options.AutoArrange)
            return;
        var current = _files!.Items.ToDictionary(item => item.Path, item => item.Cell, StringComparer.OrdinalIgnoreCase);
        var cells = _grid.Move(current, keys, (int)Math.Round(moved.X / CellWidth), (int)Math.Round(moved.Y / CellHeight), _covered);
        foreach (var item in _files.Items)
            MoveItem(item, cells[item.Path]);
        Options.IconCells = cells;
        _shell.Settings.SaveSoon();
    }

    private DesktopItem? TargetOf(DragEventArgs e)
    {
        var hit = (e.OriginalSource as FrameworkElement)?.DataContext as DesktopItem;
        var dragged = DraggedItems(e) ?? [];
        return hit?.Kind is DesktopItemKind.Folder or DesktopItemKind.RecycleBin && !dragged.Contains(hit.Path) ? hit : null;
    }

    private static string[]? DraggedItems(DragEventArgs e) => (e.Data.GetData(MoveFormat) as string)?.Split('\n');

    // Verschieben oder Kopieren
    private DragDropEffects EffectOf(DragEventArgs e, DesktopItem? target)
    {
        if (_files is null)
            return DragDropEffects.None;
        if (target is null && e.Data.GetDataPresent(MoveFormat))
            return Options.AutoArrange ? DragDropEffects.None : DragDropEffects.Move;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files)
            return DragDropEffects.None;
        DragDropEffects wanted;
        if (target?.Kind == DesktopItemKind.RecycleBin || (e.KeyStates & DragDropKeyStates.ShiftKey) != 0)
            wanted = DragDropEffects.Move;
        else if ((e.KeyStates & DragDropKeyStates.ControlKey) != 0)
            wanted = DragDropEffects.Copy;
        else
            wanted = string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(target?.Path ?? _files.UserFolder), StringComparison.OrdinalIgnoreCase)
                ? DragDropEffects.Move : DragDropEffects.Copy;
        return (e.AllowedEffects & wanted) != 0 ? wanted : e.AllowedEffects & DragDropEffects.Copy;
    }

    // Tastatur
    private void OnKey(object sender, KeyEventArgs e)
    {
        var control = Keyboard.Modifiers == ModifierKeys.Control;
        switch (e.Key)
        {
            case Key.Enter: OpenSelection(); break;
            case Key.Delete: Recycle(); break;
            case Key.F2: Rename(); break;
            case Key.F5: _files?.Refresh(); break;
            case Key.C when control: CopySelection(cut: false); break;
            case Key.X when control: CopySelection(cut: true); break;
            case Key.V when control: Paste(); break;
            case Key.Escape: Icons.SelectedItems.Clear(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Open(DesktopItem item) => _shell.Open(item.Path);

    private void OpenSelection()
    {
        foreach (var item in Selection.Take(10).ToArray())
            Open(item);
    }

    private void Recycle()
    {
        ShellActions.Recycle(_handle, SelectedFiles());
        _files?.Refresh();
    }

    private string[] SelectedFiles() => Selection.Where(item => item.IsFile).Select(item => item.Path).ToArray();

    private void CopySelection(bool cut)
    {
        var files = SelectedFiles();
        if (files.Length == 0)
            return;
        var list = new StringCollection();
        list.AddRange(files);
        var data = new DataObject();
        data.SetFileDropList(list);
        data.SetData(DropEffectFormat, new MemoryStream(BitConverter.GetBytes((int)(cut ? DragDropEffects.Move : DragDropEffects.Copy))));
        Clipboard.SetDataObject(data, copy: true);
    }

    private void Paste()
    {
        if (_files is null || !Clipboard.ContainsFileDropList())
            return;
        var files = Clipboard.GetFileDropList().Cast<string>().ToArray();
        var effect = Clipboard.GetDataObject()?.GetData(DropEffectFormat) is MemoryStream { Length: >= 4 } stream ? BitConverter.ToInt32(stream.ToArray()) : (int)DragDropEffects.Copy;
        if ((effect & (int)DragDropEffects.Move) == 0)
            ShellActions.Copy(_handle, files, _files.UserFolder);
        else if (ShellActions.Move(_handle, files, _files.UserFolder))
            Clipboard.Clear();
        _files.Refresh();
    }

    // Umbenennen direkt am Symbol
    private void Rename()
    {
        if (Selection.FirstOrDefault(item => item.IsFile) is { } item)
            item.IsRenaming = true;
    }

    private void OnRenameShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox { IsVisible: true, DataContext: DesktopItem item } editor)
            return;
        editor.Text = item.Name;
        editor.Focus();
        var length = item.Kind == DesktopItemKind.File ? Path.GetFileNameWithoutExtension(item.Name).Length : item.Name.Length;
        editor.Select(0, length);
    }

    private void OnRenameKey(object sender, KeyEventArgs e)
    {
        var item = (DesktopItem)((TextBox)sender).DataContext;
        if (e.Key == Key.Escape)
            item.IsRenaming = false;
        else if (e.Key == Key.Enter)
            FinishRename(item, ((TextBox)sender).Text);
        else
            return;
        e.Handled = true;
        Icons.Focus();
    }

    private void OnRenameDone(object sender, RoutedEventArgs e)
    {
        if (((TextBox)sender).DataContext is DesktopItem item)
            FinishRename(item, ((TextBox)sender).Text);
    }

    private void FinishRename(DesktopItem item, string text)
    {
        if (!item.IsRenaming)
            return;
        item.IsRenaming = false;
        var name = text.Trim();
        if (name.Length == 0 || name == item.Name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return;
        var file = item.FileNameFor(name);
        if (ShellActions.Rename(_handle, item.Path, file) && Options.IconCells.Remove(item.Path, out var cell))
            Options.IconCells[Path.Combine(Path.GetDirectoryName(item.Path)!, file)] = cell;
        _files?.Refresh();
    }

    // Kontextmenüs
    private void OnMenu(object sender, ContextMenuEventArgs e)
    {
        var menu = ((FrameworkElement)sender).ContextMenu!;
        menu.Items.Clear();
        Activate();
        if ((e.OriginalSource as FrameworkElement)?.DataContext is DesktopItem || (e.CursorLeft < 0 && Selection.Any()))
            FillItemMenu(menu);
        else
            FillDesktopMenu(menu);
        if (menu.Items.Count == 0)
            e.Handled = true;
    }

    private void FillItemMenu(ContextMenu menu)
    {
        var items = Selection.ToArray();
        if (items.Length == 0)
            return;
        var single = items.Length == 1 ? items[0] : null;
        menu.Add("external", Texts.Get("common.open"), OpenSelection, gesture: "Enter");
        if (single is { Kind: DesktopItemKind.File } && single.Extension.ToLowerInvariant() is ".exe" or ".lnk" or ".bat" or ".cmd" or ".msi")
            menu.Add("shield", Texts.Get("common.admin"), () => ShellActions.Open(single!.Path, "runas"));
        if (items.Any(item => item.IsFile))
        {
            if (single is not null)
                menu.Add("folder", Texts.Get("common.location"), () => ShellActions.Reveal(single.Path));
            menu.AddSeparator();
            menu.Add("cut", Texts.Get("common.cut"), () => CopySelection(cut: true), gesture: Texts.Get("key.ctrl") + "+X");
            menu.Add("copy", Texts.Get("common.copy"), () => CopySelection(cut: false), gesture: Texts.Get("key.ctrl") + "+C");
            if (single is not null)
                menu.Add("edit", Texts.Get("common.rename"), Rename, gesture: "F2");
            menu.Add("trash", Texts.Get("common.recycle"), Recycle, gesture: Texts.Get("key.del"));
        }
        if (single is { IsFile: true })
        {
            menu.AddSeparator();
            menu.Add("info", Texts.Get("common.properties"), () => ShellActions.ShowProperties(single.Path));
        }
    }

    private void FillDesktopMenu(ContextMenu menu)
    {
        if (_files is not null)
        {
            menu.Add("restart", Texts.Get("desktop.refresh"), () =>
            {
                _files.Refresh();
                _files.ReloadIcons();
            }, gesture: "F5");
            menu.Add(Options.AutoArrange ? "check" : null, Texts.Get("set.arrange"), ToggleArrange);
            menu.Add(Options.ShowIcons ? "check" : null, Texts.Get("set.icons"), () => Options.ShowIcons = !Options.ShowIcons);
            menu.AddSeparator();
            menu.Add("folder", Texts.Get("desktop.newfolder"), NewFolder);
            menu.Add("file", Texts.Get("common.paste"), Paste, Clipboard.ContainsFileDropList(), Texts.Get("key.ctrl") + "+V");
            menu.AddSeparator();
        }
        if (Monitors.All().Count > 1)
            FillWallpaperMenu(menu.AddSubmenu("image", Texts.Get("desktop.wallpaper.monitor")));
        menu.Add("palette", Texts.Get("desktop.personalize"), () => _shell.OpenSettings("appearance"));
        menu.Add("display", Texts.Get("windows.display"), () => _shell.Open("ms-settings:display"));
        menu.Add("settings", Texts.Get("settings.title"), () => _shell.OpenSettings());
        menu.AddSeparator();
        menu.Add("signout", Texts.Get("shell.exit"), _shell.Exit);
    }

    private void FillWallpaperMenu(MenuItem wallpaperMenu)
    {
        var own = Options.Wallpapers.GetValueOrDefault(_monitor.Id);
        var id = _monitor.Id;
        wallpaperMenu.Add(null, Texts.Get("desktop.wallpaper.same"), () => Options.SetWallpaperFor(id, null), check: own is null);
        wallpaperMenu.AddSeparator();
        foreach (var name in DesktopSettings.BuiltInWallpapers)
            wallpaperMenu.Add(null, Wallpapers.NameOf(name), () => Options.SetWallpaperFor(id, name), check: own == name);
        wallpaperMenu.AddSeparator();
        var custom = own is not null && !DesktopSettings.IsBuiltIn(own);
        wallpaperMenu.Add(null, Texts.Get("set.wallpaper.own"), () =>
        {
            if (Pictures.Choose(this) is { } path)
                Options.SetWallpaperFor(id, path);
        }, check: custom);
    }

    // Automatische Anordnung umschalten
    private void ToggleArrange()
    {
        if (Options.AutoArrange)
            Options.IconCells = _files!.Items.ToDictionary(item => item.Path, item => item.Cell);
        Options.AutoArrange = !Options.AutoArrange;
    }

    private void NewFolder()
    {
        if (_files!.CreateFolder(Texts.Get("desktop.newfolder.name")) is not { } path)
            return;
        _files.Refresh();
        if (_files.Items.FirstOrDefault(item => item.Path.Equals(path, StringComparison.OrdinalIgnoreCase)) is not { } created)
            return;
        Icons.SelectedItem = created;
        created.IsRenaming = true;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_files is not null)
            _files.Changed -= LayoutIcons;
        _shell.Settings.Changed -= OnSettingsChanged;
        ThemeManager.Changed -= OnThemeChanged;
        Texts.Changed -= RefreshNames;
        _shell.Status.PropertyChanged -= OnStatusChanged;
    }

    private static DesktopItem ItemOf(object container) => (DesktopItem)((FrameworkElement)container).DataContext;

    private static DependencyProperty Register<T>(string name, T value) =>
        DependencyProperty.Register(name, typeof(T), typeof(DesktopWindow), new PropertyMetadata(value));
}
