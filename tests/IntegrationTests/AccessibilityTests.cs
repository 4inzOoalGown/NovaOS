using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Appearance;
using NovaOS.Core.Settings;
using NovaOS.Desktop;
using NovaOS.Dock;
using NovaOS.Launcher;
using NovaOS.Native.Windows;
using NovaOS.Settings;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.IntegrationTests;

public sealed class AccessibilityTests
{
    private static readonly Palette NightSky = Palette.Contrast(Color("#000000"), Color("#FFFFFF"), Color("#D6B4FD"), Color("#2B2B2B"), Color("#8080FF"));

    [Fact]
    public Task Every_control_has_a_name() => WithShell(async shell =>
    {
        var missing = new SortedSet<string>();
        shell.ToggleLauncher();
        await Pause();
        Check(Window<LauncherWindow>(), "Startmenü", missing);
        ((LauncherViewModel)Window<LauncherWindow>().DataContext).ShowAll = true;
        await Pause();
        Check(Window<LauncherWindow>(), "Alle Programme", missing);
        shell.CloseLauncher();
        var desktop = shell.Settings.Current.Desktop;
        (desktop.ShowCalendar, desktop.ShowNetwork, desktop.ShowNotes) = (true, true, true);
        await Pause();
        Check(Window<DesktopWindow>(), "Desktop", missing);
        foreach (var page in SettingsViewModel.Pages)
        {
            shell.OpenSettings(page.Id);
            await Pause();
            Check(Window<SettingsWindow>(), page.Id, missing);
        }
        foreach (var (tool, page) in new (NovaTool, string?)[]
        {
            (NovaTool.Explorer, null), (NovaTool.Monitor, "processes"), (NovaTool.Monitor, "usage"), (NovaTool.Monitor, "boost"), (NovaTool.Monitor, "performance"), (NovaTool.Monitor, "startup"), (NovaTool.Monitor, "services"),
            (NovaTool.Gaming, "library"), (NovaTool.Gaming, "performance"), (NovaTool.Gaming, "mode"), (NovaTool.Store, "discover"), (NovaTool.Store, "installed"),
            (NovaTool.Store, "updates"), (NovaTool.Store, "sources"), (NovaTool.Update, "available"), (NovaTool.Update, "history"), (NovaTool.Update, "control"), (NovaTool.Update, "nova"),
        })
        {
            shell.OpenTool(tool, page);
            await Pause(400);
            Check(Application.Current.Windows.OfType<NovaWindow>().Single(window => window.GetType().Name == tool + "Window"), $"{tool} {page}", missing);
        }
        shell.OpenCheck();
        var check = Window<CheckWindow>();
        Assert.True(await WpfHost.Until(() => check.Report is not null, 40000));
        await Pause();
        InterfaceTests.Save("Selbstprüfung", check);
        Check(check, "Selbstprüfung", missing);
        shell.OpenWelcome();
        await Pause();
        Check(Window<WelcomeWindow>(), "Willkommen", missing);
        var dock = Window<DockWindow>();
        dock.ToggleKeys();
        Check(dock, "Dock", missing);
        foreach (var button in new[] { dock.QuickButton, dock.ClockButton })
        {
            StoreTests.Click(button);
            await Pause(400);
            Check(Application.Current.Windows.OfType<FlyoutWindow>().Single(), button.Name, missing);
        }
        Assert.True(missing.Count == 0, string.Join('\n', missing));
    });

    [Fact]
    public Task Dock_works_with_the_keyboard() => WithShell(async shell =>
    {
        shell.OpenSettings();
        await Pause();
        var dock = Window<DockWindow>();
        Assert.False(dock.StartButton.Focusable);
        shell.FocusDock();
        await Pause();
        Assert.True(dock.HasKeys);
        Assert.True(dock.StartButton.IsKeyboardFocused);
        InterfaceTests.Save("Dock Tastatur", dock);
        Press(dock, Key.End);
        Assert.True(dock.DesktopButton.IsKeyboardFocused);
        Press(dock, Key.Right);
        Assert.True(dock.StartButton.IsKeyboardFocused);
        Press(dock, Key.Left);
        Press(dock, Key.Left);
        Assert.True(dock.ClockButton.IsKeyboardFocused);
        Press(dock, Key.Enter);
        Assert.True(await WpfHost.Until(() => Application.Current.Windows.OfType<CalendarFlyout>().Any()));
        Assert.True(await WpfHost.Until(() => !dock.HasKeys));
        Application.Current.Windows.OfType<CalendarFlyout>().Single().CloseOnce();
        shell.FocusDock();
        await Pause();
        Assert.True(dock.HasKeys);
        Press(dock, Key.Escape);
        Assert.False(dock.HasKeys);
        Assert.False(dock.StartButton.Focusable);
        shell.Settings.Current.Dock.Enabled = false;
        shell.FocusDock();
        Assert.False(shell.DockKeyFailed);
    });

    [Fact]
    public Task Text_size_grows_windows_and_keeps_them_on_screen() => WithShell(async shell =>
    {
        shell.OpenSettings("appearance");
        shell.ToggleLauncher();
        await Pause();
        var (settings, launcher) = (Window<SettingsWindow>(), Window<LauncherWindow>());
        var (before, small) = (settings.ActualWidth, launcher.ActualWidth);
        Assert.InRange(settings.ActualWidth, 1, SystemParameters.WorkArea.Width + 1);
        Assert.InRange(settings.ActualHeight, 1, SystemParameters.WorkArea.Height + 1);
        shell.CloseLauncher();
        shell.Settings.Current.Appearance.TextSize = 150;
        await Pause();
        shell.ToggleLauncher();
        await Pause();
        var area = SystemParameters.WorkArea;
        Assert.Equal(1.5, ThemeManager.TextScale);
        Assert.InRange(settings.ActualWidth, Math.Min(before + 1, area.Width - 1), area.Width + 1);
        Assert.InRange(settings.ActualHeight, settings.MinHeight, area.Height + 1);
        Assert.InRange(launcher.ActualWidth, small + 1, area.Width + 1);
        InterfaceTests.Save("Große Schrift Einstellungen", settings);
        InterfaceTests.Save("Große Schrift Startmenü", launcher);
        shell.CloseLauncher();
        var desktop = shell.Settings.Current.Desktop;
        (desktop.ShowCalendar, desktop.ShowNetwork, desktop.ShowNotes) = (true, true, true);
        shell.OpenWelcome();
        await Pause(500);
        InterfaceTests.Save("Große Schrift Desktop", Window<DesktopWindow>());
        InterfaceTests.Save("Große Schrift Willkommen", Window<WelcomeWindow>());
        var menu = new ContextMenu { PlacementTarget = settings };
        menu.Add(null, "Eintrag", () => { });
        var parent = menu.AddSubmenu(null, "Weitere");
        parent.Add(null, "Unterpunkt", () => { });
        menu.IsOpen = true;
        parent.IsSubmenuOpen = true;
        await Pause();
        var (outer, inner) = (Height(menu.Items[0]), Height(parent.Items[0]));
        Assert.InRange(inner / outer, 0.98, 1.02);
        menu.IsOpen = false;
        shell.Settings.Current.Appearance.TextSize = 100;
        await Pause();
        Assert.Equal(before, settings.ActualWidth, 1);

        static double Height(object item)
        {
            var element = (FrameworkElement)item;
            var root = (Visual)PresentationSource.FromVisual(element)!.RootVisual;
            return element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize)).Height;
        }
    });

    [Fact]
    public Task Contrast_theme_replaces_colors_and_picture() => WithShell(async shell =>
    {
        shell.OpenSettings("appearance");
        shell.ToggleLauncher();
        var desktop = Window<DesktopWindow>();
        var picture = desktop.FindVisualChildren<Image>().Single(image => image.Name == "Picture");
        Assert.True(await WpfHost.Until(() => picture.Source is not null));
        ThemeManager.Apply(shell.Settings.Current.Appearance, NightSky);
        await Pause();
        Assert.Null(picture.Source);
        Assert.True(Window<SettingsWindow>().FindVisualChildren<Settings.Pages.AppearancePage>().Single().Contrast.IsVisible);
        Assert.Equal(Colors.Black, Brush("Nova.Glass"));
        Assert.Equal(Colors.White, Brush("Nova.TextMuted"));
        Assert.Equal(Colors.White, Brush("Nova.Border"));
        InterfaceTests.Save("Kontrast Einstellungen", Window<SettingsWindow>());
        InterfaceTests.Save("Kontrast Startmenü", Window<LauncherWindow>());
        InterfaceTests.Save("Kontrast Dock", Window<DockWindow>());
        InterfaceTests.Save("Kontrast Desktop", desktop);
        shell.CloseLauncher();
        ThemeManager.Apply(shell.Settings.Current.Appearance, null);
        Assert.True(await WpfHost.Until(() => picture.Source is not null));

        static System.Windows.Media.Color Brush(string name) => ((SolidColorBrush)Application.Current.FindResource(name)).Color;
    });

    [Fact]
    public Task Wallpaper_is_kept_when_only_colors_change() => WithShell(async shell =>
    {
        var picture = Window<DesktopWindow>().FindVisualChildren<Image>().Single(image => image.Name == "Picture");
        Assert.True(await WpfHost.Until(() => picture.Source is not null));
        var first = picture.Source;
        shell.Settings.Current.Appearance.Transparency = 10;
        shell.Settings.Current.Appearance.Accent = "#22D3EE";
        await Pause(400);
        Assert.Same(first, picture.Source);
        shell.Settings.Current.Desktop.Wallpaper = "aurora";
        shell.Settings.Current.Desktop.Wallpaper = "dusk";
        Assert.True(await WpfHost.Until(() => picture.Source != first));
        var dusk = picture.Source;
        await Pause(500);
        Assert.Same(dusk, picture.Source);
    });

    [Fact]
    public Task Locked_session_and_theme_messages_arrive() => WpfHost.Run(async () =>
    {
        using var messages = new SystemMessages();
        var locked = new List<bool>();
        var themes = 0;
        messages.SessionLocked += locked.Add;
        messages.SystemThemeChanged += () => themes++;
        var window = messages.Handle;
        foreach (var reason in new[] { 7, 8, 5 })
            SendMessage(window, SessionLock.Message, reason, 0);
        SendMessage(window, 0x15, 0, 0);
        SendMessage(window, 0x31A, 0, 0);
        SendMessage(window, 0x1A, 0x43, 0);
        Assert.Equal([true, false], locked);
        Assert.Equal(0, themes);
        await Task.Delay(500);
        Assert.Equal(1, themes);
    });

    [Theory]
    [InlineData("12:00:00.000", false, 2015)]
    [InlineData("12:00:59.400", false, 615)]
    [InlineData("12:00:58.900", false, 1115)]
    [InlineData("12:00:00.250", true, 765)]
    [InlineData("23:59:59.999", true, 16)]
    public void Status_is_read_only_as_often_as_needed(string time, bool seconds, int expected) =>
        Assert.Equal(expected, StatusService.NextTick(DateTime.Parse(time, System.Globalization.CultureInfo.InvariantCulture), seconds).TotalMilliseconds, 1);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);

    private static async Task WithShell(Func<NovaShell, Task> action)
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: false, Dispatcher.CurrentDispatcher, values: new MemoryValues(), packages: new MemoryPackages(), updates: new MemoryUpdates());
                shell.Settings.Current.Appearance.Language = LanguageMode.German;
                await shell.StartAsync(null);
                foreach (var welcome in Application.Current.Windows.OfType<WelcomeWindow>().ToArray())
                    welcome.Close();
                await Pause();
                await action(shell);
            });
        }
        finally
        {
            await WpfHost.Run(() =>
            {
                ThemeManager.Apply(new AppearanceSettings());
                return Task.CompletedTask;
            });
            Directory.Delete(folder, recursive: true);
        }
    }

    // Bedienelemente ohne Namen für Sprachausgaben
    private static void Check(Window window, string place, SortedSet<string> missing)
    {
        var checkedCount = 0;
        foreach (var control in window.FindVisualChildren<Control>().Where(control => control is { IsVisible: true, IsEnabled: true, Focusable: true, IsTabStop: true }))
        {
            if (control is ScrollViewer or ScrollBar or Thumb || UIElementAutomationPeer.CreatePeerForElement(control) is not { } peer)
                continue;
            checkedCount++;
            var name = peer.GetName();
            if (string.IsNullOrWhiteSpace(name) || name.Contains(" { ", StringComparison.Ordinal) || name == control.DataContext?.GetType().FullName || name == (control as ContentControl)?.Content?.GetType().FullName)
                missing.Add($"{place}: {control.GetType().Name} {control.Name} [{control.DataContext?.GetType().Name}] '{name}'");
        }
        if (checkedCount == 0)
            missing.Add($"{place}: nichts erreichbar");
    }

    private static void Press(Window window, Key key)
    {
        var target = (UIElement)Keyboard.FocusedElement;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
    }

    private static T Window<T>() where T : Window => Application.Current.Windows.OfType<T>().First();

    private static async Task Pause(int milliseconds = 250)
    {
        await Task.Delay(milliseconds);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static NovaColor Color(string text) => NovaColor.Parse(text);
}
