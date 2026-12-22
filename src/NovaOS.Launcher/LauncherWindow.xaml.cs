using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using NovaOS.Core.Apps;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Launcher;

public partial class LauncherWindow
{
    private readonly INovaShell _shell;
    private readonly LauncherViewModel _model;
    private bool _allowClose;

    public LauncherWindow(INovaShell shell)
    {
        _shell = shell;
        _model = new LauncherViewModel(shell);
        InitializeComponent();
        DataContext = _model;
        PreviewKeyDown += OnKey;
        PreviewTextInput += OnText;
        Deactivated += (_, _) => Hide();
        Closing += (_, e) => e.Cancel = !_allowClose;
    }

    public void Open(PixelRect dock, MonitorInfo monitor, DockEdge edge, int anchor)
    {
        _model.Reset();
        var width = DockLayout.Scale(Width, monitor.Scale);
        var height = Math.Min(DockLayout.Scale(700, monitor.Scale), monitor.Bounds.Height - dock.Height * (edge is DockEdge.Top or DockEdge.Bottom ? 1 : 0) - DockLayout.Scale(60, monitor.Scale));
        var place = DockLayout.Flyout(dock, monitor.Bounds, edge, anchor, width, height, monitor.Scale);
        Root.Opacity = 0;
        new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
        MoveTo(place);
        Show();
        MoveTo(place);
        WindowActions.Activate(Handle);
        Activate();
        Search.Focus();
        Motion.Enter(Root, y: edge == DockEdge.Top ? -14 : 14);
    }

    public void CloseForever()
    {
        _allowClose = true;
        Close();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape when _model.Query.Length > 0:
                _model.Query = "";
                Search.Focus();
                break;
            case Key.Escape:
                Hide();
                break;
            case Key.Down when _model.View == LauncherView.Results:
                Select(_model.Selected + 1);
                break;
            case Key.Up when _model.View == LauncherView.Results:
                Select(_model.Selected - 1);
                break;
            case Key.Down when Search.IsKeyboardFocused:
                Search.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                break;
            case Key.Enter when _model.View == LauncherView.Results:
                Run(_model.Results.ElementAtOrDefault(_model.Selected));
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // Tippen landet immer in der Suche
    private void OnText(object sender, TextCompositionEventArgs e)
    {
        if (Search.IsKeyboardFocused || string.IsNullOrWhiteSpace(e.Text) || char.IsControl(e.Text[0]))
            return;
        Search.Focus();
        Search.AppendText(e.Text);
        Search.CaretIndex = Search.Text.Length;
        e.Handled = true;
    }

    private void Select(int index)
    {
        if (_model.Results.Count == 0)
            return;
        _model.Selected = Math.Clamp(index, 0, _model.Results.Count - 1);
        ResultList.ScrollIntoView(_model.Results[_model.Selected]);
    }

    private void Run(ResultItem? item)
    {
        if (_model.Run(item))
            Hide();
    }

    private void OnApp(object sender, RoutedEventArgs e)
    {
        Hide();
        _shell.Apps.Launch(((AppItem)((FrameworkElement)sender).DataContext).App);
    }

    private void OnResultClick(object sender, MouseButtonEventArgs e) => Run((ResultItem)((FrameworkElement)sender).DataContext);

    private void OnAll(object sender, RoutedEventArgs e)
    {
        _model.ShowAll = true;
        Search.Focus();
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        _model.ShowAll = false;
        Search.Focus();
    }

    private void OnAppMenu(object sender, ContextMenuEventArgs e) =>
        ShowMenu((FrameworkElement)sender, ((AppItem)((FrameworkElement)sender).DataContext).App, e);

    private void OnResultMenu(object sender, ContextMenuEventArgs e)
    {
        var owner = (FrameworkElement)sender;
        e.Handled = true;
        switch ((owner.DataContext as ResultItem)?.Result)
        {
            case { App: { } app }:
                ShowMenu(owner, app, e);
                break;
            case { Path: { } path }:
                ShowFileMenu(owner, path);
                break;
            case { Kind: Core.Search.SearchKind.Window, Window: var handle } when _shell.Windows.Windows.FirstOrDefault(window => window.Handle == handle) is { } window:
                var windowMenu = new ContextMenu { PlacementTarget = owner };
                WindowMenu.Fill(windowMenu, window, _shell.Windows, Hide);
                windowMenu.IsOpen = true;
                break;
        }
    }

    private void ShowFileMenu(FrameworkElement owner, string path)
    {
        var menu = new ContextMenu { PlacementTarget = owner };
        menu.Add("external", Texts.Get("common.open"), () =>
        {
            Hide();
            _shell.Open(path);
        });
        menu.Add("folder", Texts.Get("common.location"), () =>
        {
            Hide();
            ShellActions.Reveal(path);
        });
        menu.AddSeparator();
        menu.Add("copy", Texts.Get("common.copypath"), () => Clipboard.SetDataObject(path));
        menu.IsOpen = true;
    }

    private void ShowMenu(FrameworkElement owner, AppEntry app, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var menu = new ContextMenu { PlacementTarget = owner };
        menu.Add("external", Texts.Get("common.open"), () => Launch(app, false));
        if (app.TargetPath is not null)
        {
            menu.Add("shield", Texts.Get("common.admin"), () => Launch(app, true));
            menu.Add("folder", Texts.Get("common.location"), () =>
            {
                Hide();
                ShellActions.Reveal(app.TargetPath);
            });
        }
        menu.AddSeparator();
        AddPin(menu, _shell.Apps.IsPinnedToLauncher(app.Id), "launcher", () => _shell.Apps.ToggleLauncherPin(app.Id, app.Name));
        AddPin(menu, _shell.Apps.IsPinnedToDock(app.Id), "dock", () => _shell.Apps.ToggleDockPin(app.Id, app.Name));
        menu.AddSeparator();
        menu.Add("trash", Texts.Get("launcher.uninstall"), () =>
        {
            Hide();
            _shell.Open("ms-settings:appsfeatures");
        });
        menu.IsOpen = true;
    }

    private static void AddPin(ContextMenu menu, bool pinned, string place, Action toggle) =>
        menu.Add(pinned ? "unpin" : "pin", Texts.Get($"{place}.{(pinned ? "unpin" : "pin")}"), toggle);

    private void Launch(AppEntry app, bool asAdministrator)
    {
        Hide();
        _shell.Apps.Launch(app, asAdministrator);
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        Hide();
        _shell.OpenSettings();
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        Hide();
        _shell.Open(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    private void OnPower(object sender, RoutedEventArgs e)
    {
        var menu = PowerButton.ContextMenu!;
        menu.Items.Clear();
        menu.PlacementTarget = PowerButton;
        menu.Placement = PlacementMode.Top;
        AddPower(menu, "lock", PowerAction.Lock);
        AddPower(menu, "users", PowerAction.SwitchUser);
        AddPower(menu, "signout", PowerAction.SignOut);
        menu.AddSeparator();
        AddPower(menu, "moon", PowerAction.Sleep);
        AddPower(menu, "restart", PowerAction.Restart);
        AddPower(menu, "power", PowerAction.ShutDown);
        menu.AddSeparator();
        menu.Add("close", Texts.Get("shell.exit"), _shell.Exit);
        menu.IsOpen = true;
    }

    private void AddPower(ContextMenu menu, string icon, PowerAction action) =>
        menu.Add(icon, Texts.Get($"power.{action.ToString().ToLowerInvariant()}"), () =>
        {
            Hide();
            _shell.Power(action);
        });
}
