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
    public void Hotkey_is_registered_and_released() => WpfHost.Run(() =>
    {
        Window first = new(), second = new();
        using var one = new HotKey(new WindowInteropHelper(first).EnsureHandle());
        using var two = new HotKey(new WindowInteropHelper(second).EnsureHandle());
        Assert.True(one.Register(LauncherKey.CtrlAltSpace));
        Assert.False(two.Register(LauncherKey.CtrlAltSpace));
        one.Dispose();
        Assert.True(two.Register(LauncherKey.CtrlAltSpace));
        two.Dispose();
        first.Close();
        second.Close();
    });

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
