using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NovaOS.Core.Layout;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Overview;

// Alle Fenster eines Bildschirms auf einen Blick
public partial class OverviewWindow
{
    private const int Gap = 22, Inset = 10, Header = 30;

    private readonly INovaShell _shell;
    private readonly ObservableCollection<OverviewItem> _items = [];
    private List<PixelRect> _cards = [];
    private bool _closing, _menuOpen;

    public OverviewWindow(INovaShell shell, MonitorInfo monitor)
    {
        _shell = shell;
        Monitor = monitor;
        InitializeComponent();
        Stage.ItemsSource = _items;
        Stage.SizeChanged += (_, _) => Arrange();
        shell.Windows.Changed += Refresh;
        Deactivated += (_, _) =>
        {
            if (!_menuOpen)
                FocusLost?.Invoke();
        };
        Closing += (_, _) => _closing = true;
        Closed += (_, _) => shell.Windows.Changed -= Refresh;
    }

    public MonitorInfo Monitor { get; }

    public event Action<nint>? Chosen;
    public event Action? Dismissed;
    public event Action? FocusLost;

    protected override bool ShowsOtherWindows => true;

    private OverviewItem? Selected => _items.FirstOrDefault(item => item.IsSelected);

    public void Open()
    {
        var area = Monitor.WorkArea;
        (Left, Top) = (area.Left / Monitor.Scale, area.Top / Monitor.Scale);
        (Width, Height) = (area.Width / Monitor.Scale, area.Height / Monitor.Scale);
        Show();
        MoveTo(area);
        Refresh();
        Select(_items.FirstOrDefault(item => item.Handle == _shell.Windows.Active) ?? _items.FirstOrDefault());
        Motion.Enter(Stage, y: 0);
    }

    public void TakeFocus()
    {
        WindowActions.Activate(Handle);
        Activate();
    }

    public void CloseOnce()
    {
        if (!_closing)
            Close();
    }

    // Reihenfolge bleibt, solange die Übersicht offen ist
    private void Refresh()
    {
        var windows = _shell.Windows.On(Monitor).ToDictionary(window => window.Handle);
        var selected = _items.IndexOf(Selected!);
        foreach (var item in _items.Where(item => !windows.ContainsKey(item.Handle)).ToArray())
            _items.Remove(item);
        foreach (var item in _items)
            item.Update(windows[item.Handle]);
        var shown = _items.Select(item => item.Handle).ToHashSet();
        foreach (var window in windows.Values.Where(window => !shown.Contains(window.Handle)))
            _items.Add(new OverviewItem(window));
        Arrange();
        if (Selected is null && _items.Count > 0 && selected >= 0)
            Select(_items[Math.Min(selected, _items.Count - 1)]);
    }

    private void Arrange()
    {
        Empty.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Hint.Visibility = _items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var (width, height) = ((int)Stage.ActualWidth, (int)Stage.ActualHeight);
        if (width <= 0 || height <= 0 || _items.Count == 0)
            return;
        var sizes = _items.Select(item => ((int)(item.Window.Bounds.Width / Monitor.Scale), (int)(item.Window.Bounds.Height / Monitor.Scale))).ToArray();
        var largest = Math.Max(120, sizes.Max(size => size.Item2));
        _cards = OverviewLayout.Arrange(width, height, sizes, new OverviewMetrics(Gap, Inset, Header, Math.Min(largest, (int)(height * 0.62))));
        for (var index = 0; index < _items.Count; index++)
            _items[index].Place(_cards[index]);
    }

    private void Select(OverviewItem? item)
    {
        foreach (var other in _items)
            other.IsSelected = other == item;
    }

    private void Move(int columns, int rows)
    {
        var next = OverviewLayout.Neighbor(_cards, _items.IndexOf(Selected!), columns, rows);
        if (next >= 0 && next < _items.Count)
            Select(_items[next]);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape: Dismissed?.Invoke(); break;
            case Key.Left: Move(-1, 0); break;
            case Key.Right: Move(1, 0); break;
            case Key.Up: Move(0, -1); break;
            case Key.Down: Move(0, 1); break;
            case Key.Tab: Move(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1, 0); break;
            case Key.Home: Select(_items.FirstOrDefault()); break;
            case Key.End: Select(_items.LastOrDefault()); break;
            case Key.Enter or Key.Space when Selected is { } item: Chosen?.Invoke(item.Handle); break;
            case Key.Delete when Selected is { } item: WindowActions.Close(item.Handle); break;
            default: e.Handled = false; break;
        }
    }

    private void OnBackground(object sender, MouseButtonEventArgs e) => Dismissed?.Invoke();

    private void OnCardEnter(object sender, MouseEventArgs e) => Select(ItemOf(sender));

    private void OnCardClick(object sender, MouseButtonEventArgs e) => Chosen?.Invoke(ItemOf(sender).Handle);

    private void OnCardDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
            WindowActions.Close(ItemOf(sender).Handle);
    }

    private void OnCloseWindow(object sender, RoutedEventArgs e) => WindowActions.Close(ItemOf(sender).Handle);

    private void OnCardMenu(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var card = (FrameworkElement)sender;
        var menu = card.ContextMenu!;
        menu.Items.Clear();
        menu.PlacementTarget = card;
        WindowMenu.Fill(menu, ItemOf(sender).Window, _shell.Windows, () => Dismissed?.Invoke());
        _menuOpen = true;
        menu.Closed += Closed;
        menu.IsOpen = true;

        void Closed(object origin, RoutedEventArgs args)
        {
            menu.Closed -= Closed;
            _menuOpen = false;
        }
    }

    private static OverviewItem ItemOf(object sender) => (OverviewItem)((FrameworkElement)sender).DataContext;
}
