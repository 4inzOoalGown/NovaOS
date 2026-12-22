using System.IO;
using System.Windows;
using System.Windows.Interop;
using NovaOS.Core.Layout;
using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;
using NovaOS.Native.Hardware;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;

namespace NovaOS.IntegrationTests;

public sealed class SystemTests
{
    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    [Fact]
    public void Monitors_are_read()
    {
        var monitors = Monitors.All();
        Assert.NotEmpty(monitors);
        Assert.Single(monitors, monitor => monitor.IsPrimary);
        Assert.All(monitors, monitor =>
        {
            Assert.True(monitor.Bounds.Covers(monitor.WorkArea));
            Assert.InRange(monitor.Scale, 1, 5);
        });
    }

    [Fact]
    public async Task Measurements_are_plausible()
    {
        var status = new SystemStatus();
        status.CpuPercent();
        await Task.Delay(600, TestContext.Current.CancellationToken);
        Assert.InRange(status.CpuPercent() ?? -1, 0, 100);

        var memory = SystemStatus.Memory();
        Assert.NotNull(memory);
        Assert.InRange(memory.Total, 512UL << 20, 64UL << 40);
        Assert.InRange(memory.Percent, 0.1, 100);

        var drive = SystemStatus.SystemDrive();
        Assert.NotNull(drive);
        Assert.InRange(drive.AvailableFreeSpace, 0, drive.TotalSize);
        if (SystemStatus.Battery() is { } battery)
            Assert.InRange(battery.Percent, 0, 100);
        if (AudioVolume.Read() is { } volume)
            Assert.InRange(volume.Level, 0, 1);
    }

    [Fact]
    public async Task Radios_and_connections_are_read_without_guessing()
    {
        var radios = await Radios.ReadAsync();
        Assert.All(radios, radio => Assert.False(string.IsNullOrWhiteSpace(radio.Name)));
        Assert.All(await Radios.ConnectedBluetoothAsync(), name => Assert.False(string.IsNullOrWhiteSpace(name)));
        if (Radios.Connection() is { } connection)
            Assert.InRange(connection.Bars ?? 0, 0, 5);
        if (WpfHost.IsWine)
            Assert.Empty(radios);
        else if (AudioVolume.Read() is not null)
            Assert.False(string.IsNullOrWhiteSpace(AudioVolume.DeviceName()));
    }

    [Fact]
    public void Files_are_searched_through_the_index_or_the_user_folders()
    {
        var folders = FileFinder.UserFolders();
        Assert.InRange(folders.Count, 1, 6);
        Assert.All(folders, folder => Assert.True(Path.IsPathRooted(folder), folder));
        if (FileFinder.QueryIndex("qzxunwahrscheinlichqzx", CancellationToken.None) is { } indexed)
            Assert.Empty(indexed);
        else
            Assert.SkipUnless(WpfHost.IsWine, "Suchindex von Windows nicht erreichbar");
        Assert.Empty(FileFinder.Find("qzxunwahrscheinlichqzx", CancellationToken.None));
        Assert.Empty(FileFinder.Find("'", CancellationToken.None));
    }

    [Fact]
    public void Facts_come_from_this_system()
    {
        Assert.Contains(Environment.OSVersion.Version.Build.ToString(), SystemFacts.WindowsVersion());
        Assert.False(string.IsNullOrWhiteSpace(SystemFacts.Processor()));
    }

    [Fact]
    public async Task Installed_apps_are_found()
    {
        using var worker = new ShellWorker();
        var catalog = await worker.Run(InstalledApps.Load);
        Assert.NotEmpty(catalog.Apps);
        Assert.Equal(catalog.Apps.Count, catalog.Apps.Select(app => app.Id.ToLowerInvariant()).Distinct().Count());
        if (!WpfHost.IsWine)
            Assert.True(catalog.Apps.Count > 5);
    }

    [Fact]
    public async Task Program_icons_are_loaded()
    {
        using var worker = new ShellWorker();
        var loaded = await worker.Run(() =>
        {
            if (ShellImage.OfFile(Notepad, 64) is { } image)
                return image.Pixels.Length == image.Width * image.Height * 4 && image.Pixels.Any(value => value != 0);
            var icon = ShellImage.IconHandle(Notepad);
            ShellImage.Free(icon);
            return icon != 0;
        });
        Assert.True(loaded);
    }

    [Fact]
    public async Task Files_are_copied_moved_and_renamed()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            var source = Path.Combine(folder, "Größe & Maß.txt");
            var target = Directory.CreateDirectory(Path.Combine(folder, "Ziel")).FullName;
            File.WriteAllText(source, "Inhalt");
            using var worker = new ShellWorker();
            Assert.True(await worker.Run(() => ShellActions.Copy(0, [source], target)));
            Assert.Equal("Inhalt", File.ReadAllText(Path.Combine(target, "Größe & Maß.txt")));
            Assert.True(await worker.Run(() => ShellActions.Rename(0, source, "Neu.txt")));
            Assert.False(File.Exists(source));
            Assert.True(await worker.Run(() => ShellActions.Move(0, [Path.Combine(folder, "Neu.txt")], target)));
            Assert.Equal(2, Directory.GetFiles(target).Length);
            Assert.True(await worker.Run(() => ShellActions.Move(0, [Path.Combine(target, "Neu.txt")], target)));
            Assert.Equal(2, Directory.GetFiles(target).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Copy_in_the_same_folder_gets_a_new_name()
    {
        Assert.SkipWhen(WpfHost.IsWine, "Wine kennt FOF_RENAMEONCOLLISION nicht und fragt nach");
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            var source = Path.Combine(folder, "Notiz.txt");
            File.WriteAllText(source, "Inhalt");
            using var worker = new ShellWorker();
            Assert.True(await worker.Run(() => ShellActions.Copy(0, [source], folder)));
            Assert.Equal(2, Directory.GetFiles(folder).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Open_windows_are_listed() => WpfHost.Run(() =>
    {
        var window = new Window { Title = "Nova Prüffenster", Width = 300, Height = 200 };
        window.Show();
        var handle = new WindowInteropHelper(window).Handle;
        var info = Assert.Single(WindowList.Snapshot(), item => item.Handle == handle);
        Assert.Equal("Nova Prüffenster", info.Title);
        Assert.Equal(Environment.ProcessPath, info.ExePath, ignoreCase: true);
        Assert.True(WindowRules.BelongsInDock(info));
        window.Close();
        Assert.DoesNotContain(WindowList.Snapshot(), item => item.Handle == handle);
    });

    [Fact]
    public async Task Windows_are_arranged_inside_the_work_area()
    {
        var monitor = Monitors.All().First(screen => screen.IsPrimary);
        var gap = DockLayout.Scale(8, monitor.Scale);
        var (windows, handles) = Open("Nova Links", "Nova Rechts");
        try
        {
            Assert.True(WindowActions.Snap(handles[0], SnapZone.Left, monitor, 8));
            Assert.True(WindowActions.Snap(handles[1], SnapZone.Right, monitor, 8));
            Assert.True(await WpfHost.Until(() => Near(Frame(handles[0]), SnapLayout.Place(monitor.WorkArea, SnapZone.Left, gap))), Frame(handles[0]).ToString());
            Assert.True(Near(Frame(handles[1]), SnapLayout.Place(monitor.WorkArea, SnapZone.Right, gap)), Frame(handles[1]).ToString());
            Assert.InRange(Frame(handles[1]).Left - Frame(handles[0]).Right, gap - 2, gap + 2);

            Assert.True(WindowActions.Snap(handles[0], SnapZone.BottomRight, monitor, 0));
            Assert.True(await WpfHost.Until(() => Near(Frame(handles[0]), SnapLayout.Place(monitor.WorkArea, SnapZone.BottomRight, 0))), Frame(handles[0]).ToString());

            Assert.True(WindowActions.Tile(handles, monitor, 8));
            Assert.True(await WpfHost.Until(() => !Frame(handles[0]).Intersects(Frame(handles[1]))));
            Assert.All(handles, handle => Assert.True(monitor.WorkArea.Covers(Frame(handle)), Frame(handle).ToString()));

            Assert.True(WindowActions.Snap(handles[0], SnapZone.Maximize, monitor, 8));
            Assert.True(WindowActions.IsMaximized(handles[0]));
            WindowActions.MinimizeWindow(handles[0]);
            Assert.True(await WpfHost.Until(() => WindowActions.IsMinimized(handles[0])));
            Assert.True(WindowList.Read(handles[0])!.IsMinimized);
            WindowActions.RestoreWindow(handles[0]);
            Assert.True(await WpfHost.Until(() => !WindowActions.IsMinimized(handles[0]) && WindowActions.IsMaximized(handles[0])));

            Assert.True(WindowActions.Snap(handles[0], SnapZone.Center, monitor, 8));
            Assert.False(WindowActions.IsMaximized(handles[0]));
            var info = WindowList.Read(handles[0])!;
            Assert.Equal(monitor.Id, info.MonitorId);
            Assert.True(info.CanResize);
            Assert.True(Near(info.Bounds, WindowPlacement.Bounds(handles[0])));
        }
        finally
        {
            Close(windows);
        }
    }

    [Fact]
    public async Task Fixed_size_windows_keep_their_size()
    {
        var monitor = Monitors.All().First(screen => screen.IsPrimary);
        var (windows, handles) = Open(window => (window.ResizeMode, window.Width) = (ResizeMode.NoResize, 360), "Nova Fest");
        try
        {
            var before = Frame(handles[0]);
            Assert.False(WindowActions.CanResize(handles[0]));
            Assert.True(WindowActions.Snap(handles[0], SnapZone.Right, monitor, 8));
            var zone = SnapLayout.Place(monitor.WorkArea, SnapZone.Right, DockLayout.Scale(8, monitor.Scale));
            Assert.True(await WpfHost.Until(() => zone.Covers(Frame(handles[0]))), Frame(handles[0]).ToString());
            Assert.Equal((before.Width, before.Height), (Frame(handles[0]).Width, Frame(handles[0]).Height));
        }
        finally
        {
            Close(windows);
        }
    }

    [Fact]
    public async Task Window_moves_to_another_screen_and_back()
    {
        var monitors = Monitors.All();
        Assert.SkipUnless(monitors.Count > 1, "Nur ein Bildschirm");
        var (windows, handles) = Open("Nova Unterwegs");
        try
        {
            Assert.True(WindowActions.MoveTo(handles[0], monitors[1]));
            Assert.True(await WpfHost.Until(() => Monitors.Of(handles[0])?.Id == monitors[1].Id));
            Assert.True(monitors[1].WorkArea.Covers(Frame(handles[0])), Frame(handles[0]).ToString());
            Assert.Equal(monitors[1].Id, WindowList.Read(handles[0])!.MonitorId);

            Assert.True(WindowActions.Snap(handles[0], SnapZone.Maximize, monitors[0], 8));
            Assert.True(await WpfHost.Until(() => Monitors.Of(handles[0])?.Id == monitors[0].Id && WindowActions.IsMaximized(handles[0])));
            Assert.True(WindowActions.MoveTo(handles[0], monitors[1]));
            Assert.True(await WpfHost.Until(() => Monitors.Of(handles[0])?.Id == monitors[1].Id && WindowActions.IsMaximized(handles[0])));
        }
        finally
        {
            Close(windows);
        }
    }

    [Fact]
    public void Live_picture_of_a_window_is_registered()
    {
        Assert.SkipWhen(WpfHost.IsWine, "Wine kennt keine Fensterbilder");
        var (windows, handles) = Open("Nova Quelle", "Nova Ziel");
        try
        {
            using var thumbnail = Thumbnail.Create(handles[1], handles[0]);
            Assert.NotNull(thumbnail);
            Assert.NotNull(thumbnail.SourceSize);
            Assert.True(thumbnail.Show(new PixelRect(10, 10, 210, 160), 0.8));
            thumbnail.Hide();
            Assert.Null(Thumbnail.Create(handles[1], 0));
        }
        finally
        {
            Close(windows);
        }
    }

    [Fact]
    public void Hotkeys_are_registered_and_released() => WpfHost.Run(() =>
    {
        Window first = new(), second = new();
        using var one = new HotKeys(new WindowInteropHelper(first).EnsureHandle());
        using var two = new HotKeys(new WindowInteropHelper(second).EnsureHandle());
        var launcher = KeyChord.Of(LauncherKey.CtrlAltSpace);
        Assert.True(one.Set(1, launcher));
        Assert.True(one.Set(2, KeyChord.Of(OverviewKey.CtrlAltW)));
        Assert.False(two.Set(1, launcher));
        Assert.True(one.Set(1, null));
        Assert.True(two.Set(1, launcher));
        Assert.False(two.Set(2, KeyChord.Of(OverviewKey.CtrlAltW)));
        one.Dispose();
        Assert.True(two.Set(2, KeyChord.Of(OverviewKey.CtrlAltW)));
        two.Dispose();
        first.Close();
        second.Close();
    });

    private static (Window[] Windows, nint[] Handles) Open(params string[] titles) => Open(_ => { }, titles);

    private static (Window[] Windows, nint[] Handles) Open(Action<Window> prepare, params string[] titles)
    {
        Window[] windows = [];
        nint[] handles = [];
        WpfHost.Run(() =>
        {
            windows = titles.Select(title => new Window { Title = title, Width = 520, Height = 380 }).ToArray();
            foreach (var window in windows)
            {
                prepare(window);
                window.Show();
            }
            handles = windows.Select(window => new WindowInteropHelper(window).Handle).ToArray();
        });
        return (windows, handles);
    }

    private static void Close(Window[] windows) => WpfHost.Run(() =>
    {
        foreach (var window in windows)
            window.Close();
    });

    private static PixelRect Frame(nint window) => WindowActions.FrameOf(window) ?? WindowPlacement.Bounds(window);

    private static bool Near(PixelRect first, PixelRect second) =>
        Math.Abs(first.Left - second.Left) <= 2 && Math.Abs(first.Top - second.Top) <= 2
        && Math.Abs(first.Right - second.Right) <= 2 && Math.Abs(first.Bottom - second.Bottom) <= 2;

    [Fact]
    public async Task Reserved_space_is_given_back()
    {
        Assert.SkipWhen(WpfHost.IsWine, "Wine verkleinert den Arbeitsbereich nicht");
        PixelRect Work() => Monitors.All().First(monitor => monitor.IsPrimary).WorkArea;
        var before = Work();
        AppBar? bar = null;
        Window? window = null;
        WpfHost.Run(() =>
        {
            window = new Window();
            bar = new AppBar(new WindowInteropHelper(window).EnsureHandle());
            bar.Reserve(DockEdge.Top, DockLayout.Strip(before, DockEdge.Top, 56, 1));
        });
        Assert.SkipUnless(bar!.IsRegistered, "Kein Explorer in dieser Sitzung");
        Assert.True(await WpfHost.Until(() => Work().Height < before.Height));
        WpfHost.Run(() =>
        {
            bar.Dispose();
            window!.Close();
        });
        Assert.True(await WpfHost.Until(() => Work() == before));
    }
}
