using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Dock;

public partial class DockWindow
{
    private const int ActivateMessage = 0x6, PosChangedMessage = 0x47;
    private const double SlideMilliseconds = 160;

    public static readonly DependencyProperty CellSizeProperty = Register(nameof(CellSize), 44.0);
    public static readonly DependencyProperty IconSizeProperty = Register(nameof(IconSize), 28.0);
    public static readonly DependencyProperty BarOrientationProperty = Register(nameof(BarOrientation), Orientation.Horizontal);
    public static readonly DependencyProperty TipPlacementProperty = Register(nameof(TipPlacement), PlacementMode.Top);
    public static readonly DependencyProperty TipOffsetProperty = Register(nameof(TipOffset), 0.0);

    private readonly INovaShell _shell;
    private readonly DockViewModel _model;
    private readonly DispatcherTimer _hideTimer;
    private MonitorInfo _monitor;
    private AppBar? _appBar;
    private PixelRect _shown, _hidden;
    private bool _isHidden, _isFullscreen, _isPlacing;
    private double _slide;
    private long _slideStart;
    private FlyoutWindow? _flyout;
    private DockItem? _dragged;
    private Point _dragStart;
    private bool _wasDragged;

    public DockWindow(INovaShell shell, DockViewModel model, MonitorInfo monitor)
    {
        _shell = shell;
        _model = model;
        _monitor = monitor;
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _hideTimer.Tick += (_, _) => TryHide();
        InitializeComponent();
        DataContext = model;
        Arrange();

        shell.Settings.Changed += OnSettingsChanged;
        shell.Windows.ActiveChanged += CheckFullscreen;
        MouseEnter += (_, _) => Reveal();
        MouseLeave += (_, _) => _hideTimer.Start();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        Closed += OnClosed;
    }

    public event Action? Placed;
    public event Action? FullscreenChanged;

    public double CellSize { get => (double)GetValue(CellSizeProperty); set => SetValue(CellSizeProperty, value); }
    public double IconSize { get => (double)GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }
    public Orientation BarOrientation { get => (Orientation)GetValue(BarOrientationProperty); set => SetValue(BarOrientationProperty, value); }
    public PlacementMode TipPlacement { get => (PlacementMode)GetValue(TipPlacementProperty); set => SetValue(TipPlacementProperty, value); }
    public double TipOffset { get => (double)GetValue(TipOffsetProperty); set => SetValue(TipOffsetProperty, value); }

    public MonitorInfo Monitor => _monitor;
    public PixelRect Bounds => _shown;
    public bool IsFullscreenCovered => _isFullscreen;

    protected override bool CanActivate => false;

    private DockSettings Options => _shell.Settings.Current.Dock;
    private bool IsVertical => Options.Edge is DockEdge.Left or DockEdge.Right;

    // Ankerpunkt für das Startmenü
    public int LauncherAnchor
    {
        get
        {
            var (start, end) = IsVertical ? (_shown.Top, _shown.Bottom) : (_shown.Left, _shown.Right);
            return Options.Alignment == DockAlignment.Center ? (start + end) / 2 : start;
        }
    }

    public void MoveToMonitor(MonitorInfo monitor)
    {
        _monitor = monitor;
        Place();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Place();
    }

    protected override nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == AppBar.TaskbarCreated)
        {
            _appBar?.Forget();
            Dispatcher.BeginInvoke(Place);
        }
        else if (message == AppBar.Message && wParam == AppBar.PositionChanged)
            Dispatcher.BeginInvoke(Place);
        else if (message == AppBar.Message && wParam == AppBar.FullscreenApp)
            CheckFullscreen();
        else if (message == ActivateMessage)
            _appBar?.NotifyActivated();
        else if (message == PosChangedMessage && !_isPlacing)
            _appBar?.NotifyMoved();
        return base.OnMessage(window, message, wParam, lParam, ref handled);
    }

    private void Place()
    {
        if (Handle == 0 || _isPlacing)
            return;
        _isPlacing = true;
        var options = Options;
        PixelRect strip;
        if (options.ReserveSpace && !options.AutoHide)
        {
            _appBar ??= new AppBar(Handle);
            strip = _appBar.Reserve(options.Edge, DockLayout.Strip(_monitor.Bounds, options.Edge, options.Size, _monitor.Scale));
            if (!_appBar.IsRegistered)
                strip = FreeStrip();
        }
        else
        {
            _appBar?.Dispose();
            _appBar = null;
            strip = FreeStrip();
        }
        _shown = DockLayout.Window(strip, options.Edge, _monitor.Scale);
        _hidden = DockLayout.Hidden(_shown, Monitors.Of(Handle)?.WorkArea ?? _monitor.WorkArea, options.Edge, _monitor.Scale);
        StopSliding();
        _isHidden = options.AutoHide && !IsMouseOver && _flyout is null;
        MoveTo(_isHidden ? _hidden : _shown);
        _isPlacing = false;
        Placed?.Invoke();
    }

    private PixelRect FreeStrip()
    {
        var area = Monitors.All().FirstOrDefault(monitor => monitor.Id == _monitor.Id)?.WorkArea ?? _monitor.WorkArea;
        return DockLayout.Strip(area, Options.Edge, Options.Size, _monitor.Scale);
    }

    // Größe und Ausrichtung
    private void Arrange()
    {
        var options = Options;
        var vertical = IsVertical;
        CellSize = options.Size - 14;
        IconSize = Math.Round((options.Size - 14) * 0.62);
        BarOrientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        Bar.IsVertical = vertical;
        Bar.IsCentered = options.Alignment == DockAlignment.Center;
        Apps.Orientation = StatusArea.Orientation = BarOrientation;
        StatusArea.VerticalAlignment = vertical ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        Divider.Width = vertical ? double.NaN : 1;
        Divider.Height = vertical ? 1 : double.NaN;
        Divider.Margin = vertical ? new Thickness(8, 6, 8, 6) : new Thickness(6, 8, 6, 8);
        TimeText.TextAlignment = DateText.TextAlignment = vertical ? TextAlignment.Center : TextAlignment.Right;
        ((FrameworkElement)ClockButton.Content).Margin = vertical ? new Thickness(0) : new Thickness(10, 0, 10, 0);
        DateText.Visibility = vertical && options.Size < 64 ? Visibility.Collapsed : Visibility.Visible;
        TimeText.FontSize = vertical && options.Size < 56 ? 11 : 13;
        TipPlacement = options.Edge switch
        {
            DockEdge.Top => PlacementMode.Bottom,
            DockEdge.Left => PlacementMode.Right,
            DockEdge.Right => PlacementMode.Left,
            _ => PlacementMode.Top,
        };
        TipOffset = options.Edge switch { DockEdge.Bottom => -10, DockEdge.Top => 10, _ => 0 };
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is not (null or DockSettings) || property == nameof(DockSettings.Pinned))
            return;
        Arrange();
        Place();
    }

    private void CheckFullscreen()
    {
        var fullscreen = WindowActions.IsFullscreenOn(_monitor);
        if (fullscreen == _isFullscreen)
            return;
        _isFullscreen = fullscreen;
        CloseFlyout();
        WindowPlacement.SetTopmost(Handle, !fullscreen);
        if (fullscreen)
            WindowPlacement.SendToBottom(Handle);
        FullscreenChanged?.Invoke();
    }

    // Automatisch ausblenden
    private void Reveal()
    {
        _hideTimer.Stop();
        if (_isHidden)
            SlideTo(false);
    }

    private void TryHide()
    {
        _hideTimer.Stop();
        if (!Options.AutoHide || _isHidden || IsMouseOver || _dragged is not null)
            return;
        if (_flyout is not null || Apps.IsMouseCaptureWithin || _menuOpen)
            _hideTimer.Start();
        else
            SlideTo(true);
    }

    private void SlideTo(bool hidden)
    {
        _isHidden = hidden;
        StopSliding();
        if (!Motion.IsEnabled)
        {
            MoveTo(hidden ? _hidden : _shown);
            return;
        }
        _slide = 0;
        _slideStart = Environment.TickCount64;
        CompositionTarget.Rendering += OnSlide;
    }

    private void OnSlide(object? sender, EventArgs e)
    {
        _slide = Math.Min(1, (Environment.TickCount64 - _slideStart) / SlideMilliseconds);
        var eased = 1 - Math.Pow(1 - _slide, 3);
        var (from, to) = _isHidden ? (_shown, _hidden) : (_hidden, _shown);
        var x = (int)Math.Round((to.Left - from.Left) * eased);
        var y = (int)Math.Round((to.Top - from.Top) * eased);
        MoveTo(new PixelRect(from.Left + x, from.Top + y, from.Right + x, from.Bottom + y));
        if (_slide >= 1)
            StopSliding();
    }

    private void StopSliding() => CompositionTarget.Rendering -= OnSlide;

    // Anwendungen
    private void OnStart(object sender, RoutedEventArgs e)
    {
        CloseFlyout();
        _shell.ToggleLauncher();
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (_wasDragged)
        {
            _wasDragged = false;
            return;
        }
        var button = (Button)sender;
        var item = (DockItem)button.DataContext;
        var reopen = _flyout is WindowListFlyout list && list.Key == item.Key;
        CloseFlyout();
        _shell.CloseLauncher();
        if (_model.Activate(item) && !reopen)
            ShowFlyout(new WindowListFlyout(item, _shell), button);
    }

    private void OnItemMiddleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
            _model.Launch((DockItem)((Button)sender).DataContext);
    }

    private void OnItemDown(object sender, MouseButtonEventArgs e)
    {
        _wasDragged = false;
        _dragStart = e.GetPosition(List);
        _dragged = ((Button)sender).DataContext is DockItem { Group.IsPinned: true } item ? item : null;
    }

    private void OnItemMove(object sender, MouseEventArgs e)
    {
        if (_dragged is null || e.LeftButton != MouseButtonState.Pressed)
            return;
        var position = e.GetPosition(List);
        var (along, moved) = IsVertical ? (position.Y, position.Y - _dragStart.Y) : (position.X, position.X - _dragStart.X);
        if (!_wasDragged && Math.Abs(moved) < SystemParameters.MinimumHorizontalDragDistance * 2)
            return;
        _wasDragged = _model.IsDragging = true;
        _model.MovePinned(_dragged, (int)(along / (CellSize + 2)));
    }

    private void OnItemUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragged is not null && _wasDragged)
            _model.SaveOrder(_dragged);
        _dragged = null;
    }

    private void OnItemEnter(object sender, MouseEventArgs e) => Zoom(sender, 1.1);

    private void OnItemLeave(object sender, MouseEventArgs e) => Zoom(sender, 1);

    private static void Zoom(object sender, double scale)
    {
        if (((Button)sender).Content is not Grid { Children: [_, FrameworkElement picture, ..] })
            return;
        if (picture.RenderTransform is not ScaleTransform { IsFrozen: false } transform)
            picture.RenderTransform = transform = new ScaleTransform();
        Motion.Zoom(transform, scale);
    }

    // Menüs
    private bool _menuOpen;

    private void OnItemMenu(object sender, ContextMenuEventArgs e)
    {
        var button = (Button)sender;
        var item = (DockItem)button.DataContext;
        var menu = NewMenu(button);
        if (item.Windows.Count > 0)
        {
            foreach (var window in item.Windows.Take(12))
                menu.Add("window", window.Title, () => WindowActions.Activate(window.Handle));
            menu.AddSeparator();
        }
        if (item.Group.App is not null || item.Group.ExePath is not null)
            menu.Add(item.Windows.Count > 0 ? "plus" : "external", item.Windows.Count > 0 ? Texts.Get("dock.newwindow") : Texts.Get("common.open"), () => _model.Launch(item));
        if (item.Group.App is { TargetPath: not null } app)
            menu.Add("shield", Texts.Get("common.admin"), () => _shell.Apps.Launch(app, asAdministrator: true));
        if (item.Group.IsPinned)
            menu.Add("unpin", Texts.Get("dock.unpin"), () => _shell.Apps.ToggleDockPin(item.Key, item.Name));
        else if (item.Group.App is not null)
            menu.Add("pin", Texts.Get("dock.pin"), () => _shell.Apps.ToggleDockPin(item.Key, item.Name));
        if (item.Windows.Count > 0)
        {
            menu.AddSeparator();
            menu.Add("close", Texts.Get(item.HasMany ? "dock.closeall" : "window.close"), () =>
            {
                foreach (var window in item.Windows)
                    WindowActions.Close(window.Handle);
            });
        }
        OpenMenu(menu, e);
    }

    private void OnBarMenu(object sender, ContextMenuEventArgs e)
    {
        var menu = NewMenu(Frame);
        menu.Placement = PlacementMode.MousePoint;
        menu.Add("settings", Texts.Get("dock.settings"), () => _shell.OpenSettings("dock"));
        menu.Add("cpu", Texts.Get("dock.taskmanager"), () => _shell.Open("taskmgr.exe"));
        menu.AddSeparator();
        menu.Add("signout", Texts.Get("shell.exit"), _shell.Exit);
        OpenMenu(menu, e);
    }

    private ContextMenu NewMenu(FrameworkElement owner)
    {
        var menu = owner.ContextMenu!;
        menu.Items.Clear();
        menu.PlacementTarget = owner;
        menu.Placement = TipPlacement;
        menu.VerticalOffset = TipOffset;
        return menu;
    }

    // Menü braucht ein aktives Fenster
    private void OpenMenu(ContextMenu menu, ContextMenuEventArgs e)
    {
        e.Handled = true;
        CloseFlyout();
        _shell.CloseLauncher();
        var previous = WindowActions.Foreground;
        WindowActions.Activate(Handle);
        _menuOpen = true;
        menu.Closed += Closed;
        menu.IsOpen = true;

        void Closed(object sender, RoutedEventArgs args)
        {
            menu.Closed -= Closed;
            _menuOpen = false;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (WindowActions.Foreground == Handle && previous != 0)
                    WindowActions.Activate(previous);
            });
        }
    }

    // Status
    private void OnNetwork(object sender, RoutedEventArgs e) => _shell.Open("ms-settings:network");

    private void OnBattery(object sender, RoutedEventArgs e) => _shell.Open("ms-settings:powersleep");

    private void OnVolume(object sender, RoutedEventArgs e) => ToggleFlyout<VolumeFlyout>(VolumeButton, () => new VolumeFlyout(_shell));

    private void OnClock(object sender, RoutedEventArgs e) => ToggleFlyout<CalendarFlyout>(ClockButton, () => new CalendarFlyout(_shell));

    private void OnVolumeWheel(object sender, MouseWheelEventArgs e)
    {
        if (_shell.Status.Volume is { } volume)
            _shell.Status.SetVolume(volume.Level + Math.Sign(e.Delta) * 0.02);
    }

    private void ToggleFlyout<T>(FrameworkElement anchor, Func<T> create) where T : FlyoutWindow
    {
        var reopen = _flyout is T;
        CloseFlyout();
        _shell.CloseLauncher();
        if (!reopen)
            ShowFlyout(create(), anchor);
    }

    private void ShowFlyout(FlyoutWindow flyout, FrameworkElement anchor)
    {
        _flyout = flyout;
        flyout.Closed += (_, _) =>
        {
            if (_flyout == flyout)
                _flyout = null;
            _hideTimer.Start();
        };
        var center = anchor.PointToScreen(new Point(anchor.ActualWidth / 2, anchor.ActualHeight / 2));
        flyout.ShowAt(_shown, _monitor, Options.Edge, (int)(IsVertical ? center.Y : center.X));
    }

    private void CloseFlyout() => _flyout?.CloseOnce();

    private void OnClosed(object? sender, EventArgs e)
    {
        _hideTimer.Stop();
        StopSliding();
        CloseFlyout();
        _shell.Settings.Changed -= OnSettingsChanged;
        _shell.Windows.ActiveChanged -= CheckFullscreen;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _appBar?.Dispose();
        _appBar = null;
        base.OnClosing(e);
    }

    private static DependencyProperty Register<T>(string name, T value) =>
        DependencyProperty.Register(name, typeof(T), typeof(DockWindow), new PropertyMetadata(value));
}
