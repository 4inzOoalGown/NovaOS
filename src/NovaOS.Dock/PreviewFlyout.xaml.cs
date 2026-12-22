using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

public sealed class PreviewItem(WindowInfo window, double width, double pictureHeight) : ObservableObject
{
    private string _title = window.Title;

    public WindowInfo Window { get; private set; } = window;
    public nint Handle => Window.Handle;
    public ImageSource? Icon { get; } = AppService.WindowIcon(window.Handle);
    public double Width { get; } = width;
    public double PictureHeight { get; } = pictureHeight;
    public bool IsMinimized { get; } = window.IsMinimized;
    public nint Source { get; } = pictureHeight > 0 && !window.IsMinimized ? window.Handle : 0;
    public string Title { get => _title; private set => Set(ref _title, value); }

    public void Update(WindowInfo window)
    {
        Window = window;
        Title = window.Title;
    }
}

// Offene Fenster einer Anwendung als Live-Bilder, bei sehr vielen als Liste
public partial class PreviewFlyout
{
    private const double PictureHeight = 124, MinPicture = 150, MaxPicture = 236, ListWidth = 300, Chrome = 14;

    public static readonly DependencyProperty ListOrientationProperty = DependencyProperty.Register(
        nameof(ListOrientation), typeof(Orientation), typeof(PreviewFlyout), new PropertyMetadata(Orientation.Horizontal));

    private readonly DockItem _item;
    private readonly INovaShell _shell;
    private readonly bool _pictures, _vertical;
    private readonly double _available;
    private string _shape = "";

    public PreviewFlyout(DockItem item, INovaShell shell, MonitorInfo monitor, bool vertical)
    {
        _item = item;
        _shell = shell;
        _vertical = vertical;
        _pictures = shell.Settings.Current.Windows.Previews;
        _available = (vertical ? monitor.Bounds.Height : monitor.Bounds.Width) / monitor.Scale - 80;
        Key = item.Key;
        InitializeComponent();
        Heading.Text = item.Name;
        shell.Windows.Changed += Refresh;
        Closed += (_, _) => shell.Windows.Changed -= Refresh;
        Refresh();
    }

    public string Key { get; }
    public bool IsMenuOpen { get; private set; }
    public Orientation ListOrientation { get => (Orientation)GetValue(ListOrientationProperty); set => SetValue(ListOrientationProperty, value); }

    protected override bool CanActivate => false;
    protected override bool ShowsOtherWindows => true;

    private void Refresh()
    {
        var windows = _item.Windows;
        if (windows.Count == 0)
        {
            CloseOnce();
            return;
        }
        var shape = string.Join('|', windows.Select(window => $"{window.Handle}{(window.IsMinimized ? "-" : "+")}"));
        if (shape == _shape && List.ItemsSource is List<PreviewItem> shown)
        {
            for (var index = 0; index < shown.Count; index++)
                shown[index].Update(windows[index]);
            return;
        }
        _shape = shape;
        var widths = windows.Select(window => Math.Clamp(PictureHeight * OverviewLayout.Aspect(window.Bounds.Width, window.Bounds.Height), MinPicture, MaxPicture)).ToArray();
        var length = _vertical ? windows.Count * (PictureHeight + 46) : widths.Sum(width => width + Chrome);
        var list = !_pictures || length > _available;
        ListOrientation = list || _vertical ? Orientation.Vertical : Orientation.Horizontal;
        List.ItemsSource = windows.Select((window, index) => list
            ? new PreviewItem(window, ListWidth, 0)
            : new PreviewItem(window, (_vertical ? MaxPicture : widths[index]) + 12, PictureHeight)).ToList();
    }

    private void OnActivate(object sender, MouseButtonEventArgs e)
    {
        WindowActions.Activate(ItemOf(sender).Handle);
        CloseOnce();
    }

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
        WindowMenu.Fill(menu, ItemOf(sender).Window, _shell.Windows);
        Menus.Open(menu, Handle, open => IsMenuOpen = open);
    }

    private static PreviewItem ItemOf(object sender) => (PreviewItem)((FrameworkElement)sender).DataContext;
}
