using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Appearance;
using NovaOS.Core.Apps;
using NovaOS.Core.Layout;
using NovaOS.Core.Notifications;
using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;
using NovaOS.Desktop;
using NovaOS.Dock;
using NovaOS.Launcher;
using NovaOS.Monitor;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;
using NovaOS.Overview;
using NovaOS.Settings;
using NovaOS.Settings.Pages;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.IntegrationTests;

public sealed partial class InterfaceTests
{
    private static readonly string Source = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "src"));

    [Fact]
    public void Every_resource_used_exists() => WpfHost.Run(() =>
    {
        var names = Matches("*.xaml", ResourceKey()).Concat(Matches("*.cs", ResourceKeyInCode())).Distinct().ToArray();
        Assert.True(names.Length > 20);
        Assert.DoesNotContain(names, name => Application.Current.TryFindResource(name) is null);
    });

    [Fact]
    public void Every_icon_used_exists() => WpfHost.Run(() =>
    {
        var names = Matches("*.xaml", IconInXaml()).Concat(Matches("*.cs", IconInCode())).Concat(SettingsViewModel.Pages.Select(page => page.Icon)).Distinct().ToArray();
        Assert.True(names.Length > 20);
        Assert.DoesNotContain(names, name => !IconPaths.Names.Contains(name));
        Assert.All(IconPaths.Names, name => Assert.False(IconPaths.Find(name)!.Bounds.IsEmpty));
        Assert.All(Enum.GetValues<SnapZone>(), zone => Assert.Contains(WindowMenu.IconOf(zone), IconPaths.Names));
    });

    [Fact]
    public void Theme_changes_at_once() => WpfHost.Run(() =>
    {
        Color Background() => ((SolidColorBrush)Application.Current.FindResource("Nova.Background")).Color;
        ThemeManager.Apply(new AppearanceSettings { Theme = NovaTheme.Dark });
        var dark = Background();
        ThemeManager.Apply(new AppearanceSettings { Theme = NovaTheme.Light });
        var light = Background();
        ThemeManager.Apply(new AppearanceSettings());
        Assert.SkipWhen(SystemParameters.HighContrast, "Hoher Kontrast ist aktiv");
        Assert.True(dark.R < 40 && light.R > 200);
    });

    [Fact]
    public void Damaged_wallpapers_fall_back_to_a_plain_background() => WpfHost.Run(() =>
    {
        Assert.All(DesktopSettings.BuiltInWallpapers.Where(name => name != DesktopSettings.WallpaperPlain), name => Assert.NotNull(Wallpapers.Load(name, 320)));
        Assert.Null(Wallpapers.Load(DesktopSettings.WallpaperPlain, 320));
        Assert.All(DesktopSettings.BuiltInWallpapers, name => Assert.False(string.IsNullOrWhiteSpace(Wallpapers.NameOf(name))));

        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3], jpg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 1, 2];
            foreach (var (name, bytes) in new[] { ("kaputt.png", png), ("kaputt.jpg", jpg), ("leer.bmp", []), ("text.gif", "kein Bild"u8.ToArray()) })
            {
                var path = Path.Combine(folder, name);
                File.WriteAllBytes(path, bytes);
                Assert.Null(Wallpapers.Load(path, 320));
                Assert.NotNull(Wallpapers.Preview(path, dark: true));
            }
            Assert.Null(Wallpapers.Load(Path.Combine(folder, "fehlt.png"), 320));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    });

    [Fact]
    public async Task Whole_shell_runs_without_errors()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        var errors = new List<string>();
        var listener = new Listener(errors);
        try
        {
            await WpfHost.Run(async () =>
            {
                PresentationTraceSources.Refresh();
                PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
                PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: false, Dispatcher.CurrentDispatcher, values: new MemoryValues());
                await shell.StartAsync(null);
                Assert.False(shell.Settings.Current.FirstRun);
                Assert.NotEmpty(shell.Apps.Catalog.Apps);

                shell.ToggleLauncher();
                var launcher = Application.Current.Windows.OfType<LauncherWindow>().Single();
                var search = (LauncherViewModel)launcher.DataContext;
                search.Query = "nova 2+2";
                await Rendered();
                Assert.True(await WpfHost.Until(() => !search.IsSearchingFiles));
                search.Query = "2+2";
                Assert.Equal("= 4", search.Results[0].Title);
                search.Query = "";

                Assert.True(search.Pinned.Count >= 3, "Zu wenige Anwendungen angeheftet");
                var (first, second, third) = (search.Pinned[0], search.Pinned[1], search.Pinned[2]);
                search.Drop(second, first, DropHint.Into);
                Assert.True(search.Pinned[0].IsFolder);
                Assert.Equal([first.Id, second.Id], search.Pinned[0].Apps.Select(app => app.App.Id));
                search.Open(search.Pinned[0]);
                Assert.Equal(LauncherView.Folder, search.View);
                search.FolderName = "  Werkzeuge ";
                Assert.Equal("Werkzeuge", search.OpenFolder!.Name);
                await Rendered();
                Save("Ordner", launcher);
                search.Drop(search.FolderApps[1], search.FolderApps[0], DropHint.Before);
                Assert.Equal(second.Id, search.OpenFolder!.Apps[0].App.Id);
                search.Shift(search.FolderApps[0], 1);
                Assert.Equal(first.Id, search.OpenFolder!.Apps[0].App.Id);
                search.CloseFolder();
                Assert.Equal(LauncherView.Home, search.View);
                search.Drop(search.Pinned[1], search.Pinned[0], DropHint.Before);
                Assert.Equal(third.Id, search.Pinned[0].Id);
                Assert.True(shell.Apps.IsPinnedToLauncher(second.Id));
                search.Dissolve(search.Pinned[1]);
                Assert.DoesNotContain(search.Pinned, tile => tile.IsFolder);
                Assert.Equal([third.Id, first.Id, second.Id], search.Pinned.Take(3).Select(tile => tile.Id));

                var sample = shell.Apps.Catalog.Apps[0];
                search.AddCategory(" Prüfkategorie ", sample.Id);
                search.AddCategory("Leer");
                search.ShowAll = true;
                search.Category = "Prüfkategorie";
                await Rendered();
                Assert.Equal(sample.Id, Assert.IsType<AppItem>(Assert.Single(search.AllApps!.Cast<object>())).App.Id);
                Save("Kategorien", launcher);
                search.Category = "Leer";
                Assert.True(search.IsCategoryEmpty);
                search.RenameCategory("Leer", "Später");
                Assert.Equal("Später", search.Category);
                search.RemoveCategory("Später");
                search.RemoveCategory("Prüfkategorie");
                Assert.Null(search.Category);
                Assert.Equal(shell.Apps.Catalog.Apps.Count, search.AllApps!.Cast<object>().Count());
                search.ShowAll = false;
                foreach (var page in SettingsViewModel.Pages)
                {
                    shell.OpenSettings(page.Id);
                    await Rendered();
                }
                foreach (var edge in Enum.GetValues<DockEdge>())
                {
                    shell.Settings.Current.Dock.Edge = edge;
                    await Rendered();
                }
                foreach (var language in Enum.GetValues<LanguageMode>())
                    shell.Settings.Current.Appearance.Language = language;
                shell.Settings.Current.Dock.AutoHide = true;
                shell.Settings.Current.Desktop.Enabled = false;
                await Rendered();
                shell.Settings.Current.Desktop.Enabled = true;
                shell.Settings.Reset();
                await Rendered();
                var desktop = Application.Current.Windows.OfType<DesktopWindow>().First(window => window.Monitor.IsPrimary);
                var options = shell.Settings.Current.Desktop;
                (options.ShowCalendar, options.ShowNetwork, options.ShowNotes) = (true, true, true);
                options.Notes = "Testnotiz";
                await Rendered();
                var widgets = desktop.FindVisualChildren<Canvas>().Single(canvas => canvas.Name == "WidgetLayer").Children.OfType<FrameworkElement>().ToList();
                Assert.Equal(5, widgets.Count(widget => widget.IsVisible));
                Assert.Contains("Testnotiz", desktop.FindVisualChildren<TextBox>().Select(box => box.Text));
                Assert.Equal(42, desktop.FindVisualChildren<ItemsControl>().Single(list => list.Name == "Days").Items.Count);
                var places = widgets.Select(widget => new Rect(Canvas.GetLeft(widget), Canvas.GetTop(widget), widget.ActualWidth, widget.ActualHeight)).ToList();
                for (var one = 0; one < places.Count; one++)
                    for (var other = one + 1; other < places.Count; other++)
                        Assert.False(places[one].IntersectsWith(places[other]), $"{widgets[one].Name} und {widgets[other].Name}");
                var calendar = widgets.Single(widget => widget.Name == "Calendar");
                options.SetWidgetPlace("calendar", new WidgetPlace(600, 300));
                await Rendered();
                Assert.Equal(300, Canvas.GetTop(calendar));
                options.WidgetPlaces = [];
                await Rendered();
                Assert.NotEqual(300, Canvas.GetTop(calendar));
                Save("Desktop", desktop);
                (options.ShowCalendar, options.ShowNetwork, options.ShowNotes) = (false, false, false);

                shell.OpenSettings("appearance");
                await Rendered();
                var settings = Application.Current.Windows.OfType<SettingsWindow>().Single();
                var tiles = settings.FindVisualChildren<Button>().Select(button => button.DataContext).OfType<DesignTile>().ToList();
                Assert.Equal(Design.BuiltIn.Count, tiles.Count);
                Design.BuiltIn[2].ApplyTo(shell.Settings.Current);
                await Rendered();
                Assert.Equal("aurora", Assert.Single(tiles, tile => tile.IsCurrent).Design.Name);
                Assert.Equal("#10B981", shell.Settings.Current.Appearance.Accent);
                var saved = shell.Designs.Save(Design.From(shell.Settings.Current, "Prüfdesign"));
                Assert.Equal(saved, Assert.Single(shell.Designs.List()));
                shell.Designs.Delete("Prüfdesign", []);
                Save("Darstellung", settings);
                Design.BuiltIn[0].ApplyTo(shell.Settings.Current);

                shell.OpenSettings("control");
                await Rendered();
                Save("Windows-Einstellungen", Application.Current.Windows.OfType<SettingsWindow>().Single());
                shell.OpenTool(NovaTool.Monitor);
                var tasks = Application.Current.Windows.OfType<MonitorWindow>().Single();
                Assert.True(await WpfHost.Until(() => tasks.Processes.Items.Count > 2));
                await Task.Delay(4500);
                Save("Monitor", tasks);
                foreach (var name in new[] { "performance", "startup", "services" })
                {
                    tasks.ShowPage(name);
                    await Task.Delay(300);
                    await Rendered();
                    Save($"Monitor-{name}", tasks);
                }
                Assert.NotEmpty(tasks.Services.Items);
                tasks.Close();

                shell.OpenSettings("windows");
                await Rendered();
                Save("Einstellungen", Application.Current.Windows.OfType<SettingsWindow>().Single());
                Application.Current.Windows.OfType<SettingsWindow>().Single().Close();

                var probe = new Window { Title = "Nova Prüffenster", Width = 640, Height = 420 };
                probe.Show();
                var info = WindowList.Read(new WindowInteropHelper(probe).Handle)!;
                var monitor = Monitors.All()[0];
                var item = new DockItem("probe", shell.Apps);
                item.Update(new DockGroup("probe", "Prüfprogramm", null, false, [info, info with { IsMinimized = true }]), 0);
                foreach (var previews in new[] { true, false })
                {
                    shell.Settings.Current.Windows.Previews = previews;
                    var flyout = new PreviewFlyout(item, shell, monitor, vertical: false);
                    flyout.ShowAt(new PixelRect(0, monitor.Bounds.Bottom - 60, monitor.Bounds.Right, monitor.Bounds.Bottom), monitor, DockEdge.Bottom, 400);
                    await Rendered();
                    Assert.True(flyout.ActualWidth > 200 && flyout.ActualHeight > 60);
                    Assert.NotEqual(previews, flyout.ActualHeight < 150);
                    Save(previews ? "Vorschau" : "Fensterliste", flyout);
                    flyout.CloseOnce();
                }

                var quick = new QuickFlyout(shell);
                quick.ShowAt(new PixelRect(0, monitor.Bounds.Bottom - 60, monitor.Bounds.Right, monitor.Bounds.Bottom), monitor, DockEdge.Bottom, 900);
                await Rendered();
                Assert.Equal(6, quick.FindVisualChildren<Button>().Count(button => button.DataContext is QuickTile { Title.Length: > 0, Detail.Length: > 0 }));
                Save("Schnellzugriff", quick);
                quick.CloseOnce();

                shell.Windows.Refresh();
                Assert.True(await WpfHost.Until(() => shell.Windows.Windows.Any(window => window.Handle == info.Handle)));
                shell.ToggleOverview();
                await Rendered();
                var overview = Application.Current.Windows.OfType<OverviewWindow>().First(window => window.Monitor.Id == info.MonitorId);
                Assert.Contains(overview.FindVisualChildren<TextBlock>(), text => text.Text == "Nova Prüffenster");
                Save("Übersicht", overview);
                shell.ToggleOverview();
                Assert.Empty(Application.Current.Windows.OfType<OverviewWindow>());
                probe.Close();
            });
            Assert.Empty(errors);
            WpfHost.Run(() => Assert.DoesNotContain(Application.Current.Windows.Cast<Window>(), window => window.IsVisible && window is not Desktop.WelcomeWindow));
            Assert.True(File.Exists(Path.Combine(folder, "settings.json")));
        }
        finally
        {
            WpfHost.Run(() =>
            {
                PresentationTraceSources.DataBindingSource.Listeners.Remove(listener);
                foreach (var window in Application.Current.Windows.Cast<Window>().ToArray())
                    window.Close();
            });
            Directory.Delete(folder, recursive: true);
        }
    }

    // Testdaten, keine echten Benachrichtigungen
    private sealed class SampleNotifications : INotificationSource
    {
        public List<AppNotification> Items { get; } =
        [
            new(1, "Testprogramm A", "test.a", "Testdaten: erste Meldung", "Dieser Text stammt aus dem automatischen Test.", DateTimeOffset.Now.AddMinutes(-3)),
            new(2, "Testprogramm B", "test.b", "Testdaten: zweite Meldung", "", DateTimeOffset.Now.AddHours(-2)),
            new(3, "Testprogramm A", "test.a", "Testdaten: dritte Meldung", "Zeile eins\nZeile zwei", DateTimeOffset.Now),
        ];

        public NotificationAccess Access { get; private set; } = NotificationAccess.Unknown;

        public Task<NotificationAccess> RequestAsync() => Task.FromResult(Access = NotificationAccess.Allowed);

        public Task<IReadOnlyList<AppNotification>?> ReadAsync() => Task.FromResult<IReadOnlyList<AppNotification>?>(Items.ToList());

        public bool Remove(uint id) => Items.RemoveAll(item => item.Id == id) > 0;

        public bool Clear()
        {
            Items.Clear();
            return true;
        }
    }

    [Fact]
    public async Task Notifications_appear_only_after_consent()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                var source = new SampleNotifications();
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: true, Dispatcher.CurrentDispatcher, source, new MemoryValues());
                var service = shell.Notifications;
                Assert.Equal(NotificationState.Off, service.State);
                Assert.False(service.IsEnabled);

                shell.Settings.Current.Notifications.Enabled = true;
                Assert.True(await WpfHost.Until(() => service.State == NotificationState.Ready && service.Unread == 3));
                Assert.Equal("3", service.UnreadText);

                var monitor = Monitors.All()[0];
                var flyout = new NotificationFlyout(shell);
                flyout.ShowAt(new PixelRect(0, monitor.Bounds.Bottom - 60, monitor.Bounds.Right, monitor.Bounds.Bottom), monitor, DockEdge.Bottom, 900);
                await Rendered();
                var texts = flyout.FindVisualChildren<TextBlock>().Select(text => text.Text).ToList();
                Assert.Contains("Testprogramm A", texts);
                Assert.Contains("Testdaten: zweite Meldung", texts);
                Assert.Equal(0, service.Unread);
                Save("Benachrichtigungen", flyout);

                shell.Settings.Current.Notifications.ShowContent = false;
                await Rendered();
                texts = flyout.FindVisualChildren<TextBlock>().Select(text => text.Text).ToList();
                Assert.DoesNotContain(texts, text => text.Contains("Testdaten") || text.Contains("automatischen Test"));
                Assert.Contains("Testprogramm B", texts);

                service.Center.Remove(2);
                await Rendered();
                Assert.DoesNotContain("Testprogramm B", flyout.FindVisualChildren<TextBlock>().Select(text => text.Text));
                Assert.Equal(2, source.Items.Count);
                flyout.CloseOnce();

                shell.Settings.Current.Notifications.Enabled = false;
                Assert.Equal(NotificationState.Off, service.State);
                Assert.Empty(service.Center.Items);
            });
        }
        finally
        {
            WpfHost.Run(() =>
            {
                foreach (var window in Application.Current.Windows.Cast<Window>().ToArray())
                    window.Close();
            });
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Show_desktop_brings_windows_back_on_the_second_call()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        Window[] windows = [];
        nint[] handles = [];
        WindowService? service = null;
        SettingsStore? settings = null;
        try
        {
            WpfHost.Run(() =>
            {
                windows = [new Window { Title = "Nova Eins", Width = 420, Height = 300 }, new Window { Title = "Nova Zwei", Width = 420, Height = 300 }];
                foreach (var window in windows)
                    window.Show();
                handles = windows.Select(window => new WindowInteropHelper(window).Handle).ToArray();
                settings = new SettingsStore(Path.Combine(folder, "settings.json"));
                service = new WindowService(settings, Dispatcher.CurrentDispatcher);
                service.Refresh();
            });
            Assert.True(await WpfHost.Until(() => handles.All(handle => service!.Windows.Any(window => window.Handle == handle))));

            // Nur eigene Prüffenster
            bool Own(WindowInfo window) => handles.Contains(window.Handle);
            WpfHost.Run(() => service!.ToggleDesktop(Own));
            Assert.True(await WpfHost.Until(() => handles.All(WindowActions.IsMinimized)));
            WpfHost.Run(() => service!.ToggleDesktop(Own));
            Assert.True(await WpfHost.Until(() => !handles.Any(WindowActions.IsMinimized)));

            WpfHost.Run(() => service!.ToggleDesktop(Own));
            Assert.True(await WpfHost.Until(() => handles.All(WindowActions.IsMinimized)));
            WindowActions.RestoreWindow(handles[0]);
            Assert.True(await WpfHost.Until(() => !WindowActions.IsMinimized(handles[0])));
            WpfHost.Run(() => service!.ToggleDesktop(Own));
            Assert.True(await WpfHost.Until(() => handles.All(WindowActions.IsMinimized)));
        }
        finally
        {
            WpfHost.Run(() =>
            {
                service?.Dispose();
                settings?.Dispose();
                foreach (var window in windows)
                    window.Close();
            });
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Windows_notifications_report_their_real_state()
    {
        var source = new WindowsNotifications();
        var center = new NotificationCenter(source);
        await center.EnableAsync(ask: false);
        Assert.NotEqual(NotificationState.Off, center.State);
        if (WpfHost.IsWine)
            Assert.Equal(NotificationState.Unavailable, center.State);
        if (center.State != NotificationState.Ready)
            Assert.Empty(center.Items);
    }

    private static async Task Rendered() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    // Bilder nur auf Wunsch: Ordner in NOVAOS_SHOTS
    internal static void Save(string name, Window window)
    {
        if (Environment.GetEnvironmentVariable("NOVAOS_SHOTS") is not { Length: > 0 } folder)
            return;
        var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(folder);
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    private static IEnumerable<string> Matches(string pattern, Regex regex) => Directory.EnumerateFiles(Source, pattern, SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
        .SelectMany(file => regex.Matches(File.ReadAllText(file))).Select(match => match.Groups[1].Value);

    private static string Here([CallerFilePath] string path = "") => path;

    [GeneratedRegex(@"\{(?:Dynamic|Static)Resource (Nova\.\w+)\}")]
    private static partial Regex ResourceKey();

    [GeneratedRegex(@"(?:SetResourceReference\([\w.]+, |FindResource\()""(Nova\.\w+)""")]
    private static partial Regex ResourceKeyInCode();

    [GeneratedRegex(@"(?:Icon|Kind)=""([a-z][a-z-]*)""")]
    private static partial Regex IconInXaml();

    [GeneratedRegex(@"(?:enu\.Add(?:Submenu)?\(|Kind = )""([a-z][a-z-]*)""")]
    private static partial Regex IconInCode();

    private sealed class Listener(List<string> errors) : TraceListener
    {
        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message) => errors.Add(message ?? "");
    }
}
