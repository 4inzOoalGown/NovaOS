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
    private bool _allowClose, _dialogOpen;
    private PinTile? _pressed, _dragged;
    private Point _pressedAt;

    public LauncherWindow(INovaShell shell)
    {
        _shell = shell;
        _model = new LauncherViewModel(shell);
        InitializeComponent();
        DataContext = _model;
        PreviewKeyDown += OnKey;
        PreviewTextInput += OnText;
        Deactivated += (_, _) =>
        {
            if (!_dialogOpen && _dragged is null)
                Hide();
        };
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
            case Key.Escape when _model.View == LauncherView.Folder:
                _model.CloseFolder();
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
        if (Keyboard.FocusedElement is TextBox || string.IsNullOrWhiteSpace(e.Text) || char.IsControl(e.Text[0]))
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
        _model.CloseFolder();
        Search.Focus();
    }

    private void OnAppMenu(object sender, ContextMenuEventArgs e) =>
        ShowMenu((FrameworkElement)sender, ((AppItem)((FrameworkElement)sender).DataContext).App, e);

    // Angeheftetes: öffnen, ziehen, ablegen
    private void OnPin(object sender, RoutedEventArgs e)
    {
        var tile = (PinTile)((FrameworkElement)sender).DataContext;
        if (tile.IsFolder)
            _model.Open(tile);
        else if (tile.App is { } app)
            Launch(app.App, false);
    }

    private void OnPinDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = (PinTile)((FrameworkElement)sender).DataContext;
        _pressedAt = e.GetPosition(this);
    }

    private void OnPinMove(object sender, MouseEventArgs e)
    {
        var button = (FrameworkElement)sender;
        if (e.LeftButton != MouseButtonState.Pressed || _pressed is null || _pressed != button.DataContext)
            return;
        var moved = e.GetPosition(this) - _pressedAt;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        _dragged = _pressed;
        _pressed = null;
        button.ReleaseMouseCapture();
        DragDrop.DoDragDrop(button, new DataObject(typeof(PinTile).FullName!, _dragged.Id), DragDropEffects.Move);
        _dragged = null;
        ClearHints();
        // Während des Ziehens bleibt das Startmenü offen, auch wenn es kurz den Fokus verliert
        if (!IsActive)
        {
            WindowActions.Activate(Handle);
            Activate();
        }
    }

    private void OnPinDragOver(object sender, DragEventArgs e)
    {
        var area = (FrameworkElement)sender;
        var target = (PinTile)area.DataContext;
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (_dragged is null || _dragged == target)
        {
            ClearHints();
            return;
        }
        var part = e.GetPosition(area).X / Math.Max(1, area.ActualWidth);
        var canGroup = !_dragged.IsFolder && _model.View == LauncherView.Home;
        var hint = canGroup && part is > 0.25 and < 0.75 ? DropHint.Into : part < 0.5 ? DropHint.Before : DropHint.After;
        ClearHints(except: target);
        target.Hint = hint;
        e.Effects = DragDropEffects.Move;
    }

    private void OnPinDragLeave(object sender, DragEventArgs e) => ((PinTile)((FrameworkElement)sender).DataContext).Hint = DropHint.None;

    private void OnPinDrop(object sender, DragEventArgs e)
    {
        var target = (PinTile)((FrameworkElement)sender).DataContext;
        var (source, hint) = (_dragged, target.Hint);
        e.Handled = true;
        ClearHints();
        if (source is not null)
            _model.Drop(source, target, hint);
    }

    private void ClearHints(PinTile? except = null)
    {
        foreach (var tile in _model.Pinned.Concat(_model.FolderApps))
            if (tile != except)
                tile.Hint = DropHint.None;
    }

    // Dasselbe ohne Ziehen
    private void OnPinMenu(object sender, ContextMenuEventArgs e)
    {
        var owner = (FrameworkElement)sender;
        var tile = (PinTile)owner.DataContext;
        if (tile.IsFolder)
        {
            e.Handled = true;
            var menu = new ContextMenu { PlacementTarget = owner };
            menu.Add("folder", Texts.Get("common.open"), () => _model.Open(tile));
            menu.Add("edit", Texts.Get("common.rename"), () =>
            {
                _model.Open(tile);
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
                {
                    FolderName.Focus();
                    FolderName.SelectAll();
                });
            });
            AddShift(menu, tile);
            menu.AddSeparator();
            menu.Add("unpin", Texts.Get("launcher.folder.dissolve"), () => _model.Dissolve(tile));
            menu.IsOpen = true;
            return;
        }
        if (tile.App is null)
            return;
        ShowMenu(owner, tile.App.App, e, menu =>
        {
            AddShift(menu, tile);
            if (_model.View == LauncherView.Folder)
            {
                menu.Add("external", Texts.Get("launcher.folder.remove"), () => _model.Ungroup(tile.Id));
                return;
            }
            var partners = _model.Pinned.Where(other => other != tile).ToList();
            if (partners.Count == 0)
                return;
            var folderMenu = menu.AddSubmenu("folder", Texts.Get("launcher.folder.add"));
            foreach (var folder in partners.Where(other => other.IsFolder))
                folderMenu.Add("folder", folder.Name, () => _model.Group(tile.Id, folder.Id));
            folderMenu.AddSeparator();
            foreach (var other in partners.Where(other => !other.IsFolder).Take(12))
                folderMenu.Add("plus", Texts.Format("launcher.folder.with", other.Name), () => _model.Group(tile.Id, other.Id));
        });
    }

    private void AddShift(ContextMenu menu, PinTile tile)
    {
        var tiles = _model.View == LauncherView.Folder ? _model.FolderApps : _model.Pinned;
        var index = tiles.IndexOf(tile);
        menu.AddSeparator();
        menu.Add("left", Texts.Get("launcher.move.left"), () => _model.Shift(tile, -1), index > 0);
        menu.Add("right", Texts.Get("launcher.move.right"), () => _model.Shift(tile, 1), index >= 0 && index < tiles.Count - 1);
    }

    private void OnFolderNameKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        FolderName.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        Search.Focus();
        e.Handled = true;
    }

    // Kategorien
    private void OnChip(object sender, RoutedEventArgs e) => _model.Category = ((CategoryChip)((FrameworkElement)sender).DataContext).Key;

    private void OnNewCategory(object sender, RoutedEventArgs e) => NewCategory(null);

    private void NewCategory(string? appId)
    {
        if (Ask(Texts.Get("launcher.categories"), Texts.Get("launcher.category.name"), Texts.Get("common.create")) is { } name)
            _model.AddCategory(name, appId);
    }

    private void OnChipMenu(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var owner = (FrameworkElement)sender;
        if (((CategoryChip)owner.DataContext).Key is not { } category)
            return;
        var menu = new ContextMenu { PlacementTarget = owner };
        menu.Add("edit", Texts.Get("common.rename"), () =>
        {
            if (Ask(Texts.Get("launcher.categories"), Texts.Get("launcher.category.name"), Texts.Get("common.save"), category) is { } name)
                _model.RenameCategory(category, name);
        });
        menu.Add("trash", Texts.Get("launcher.category.remove"), () => _model.RemoveCategory(category));
        menu.IsOpen = true;
    }

    // Das Startmenü bleibt hinter der Rückfrage offen
    private string? Ask(string title, string message, string accept, string initial = "")
    {
        _dialogOpen = true;
        try
        {
            return NovaOS.UI.Controls.NovaDialog.Ask(title, message, accept, initial);
        }
        finally
        {
            _dialogOpen = false;
            WindowActions.Activate(Handle);
            Activate();
        }
    }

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

    private void ShowMenu(FrameworkElement owner, AppEntry app, ContextMenuEventArgs e, Action<ContextMenu>? extend = null)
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
        extend?.Invoke(menu);
        menu.AddSeparator();
        var categoryMenu = menu.AddSubmenu("apps", Texts.Get("launcher.categories"));
        foreach (var chip in _model.Chips.Where(chip => chip.Key is not null))
            categoryMenu.Add(null, chip.Name, () => _model.ToggleCategory(chip.Key!, app.Id), check: _model.IsIn(chip.Key!, app.Id));
        categoryMenu.AddSeparator();
        categoryMenu.Add("plus", Texts.Get("launcher.category.new"), () => NewCategory(app.Id));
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
