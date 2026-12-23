using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Monitoring;
using NovaOS.Desktop;
using NovaOS.Monitor;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

public sealed class UsageTests
{
    [Fact]
    public void Private_memory_and_foreground_are_read()
    {
        var own = ProcessReader.ReadPrivate().Single(process => process.Id == Environment.ProcessId);
        Assert.InRange(own.Memory, 1 << 20, 1L << 34);
        Assert.Null(ProcessReader.PathOf(4u));
        Assert.Null(ForegroundReader.Program(TimeSpan.FromDays(-1)));
        Assert.NotEqual("", ForegroundReader.Program(TimeSpan.FromDays(1)));
    }

    [Fact]
    public async Task Usage_is_only_counted_when_wanted_and_programs_can_be_closed()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        var paths = new NovaPaths(Path.Combine(folder, "daten"));
        var program = Path.Combine(folder, "NovaProbe.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "notepad.exe"), program);
        foreach (var language in Directory.EnumerateDirectories(Environment.SystemDirectory, "??-??").Where(path => File.Exists(Path.Combine(path, "notepad.exe.mui"))))
            File.Copy(Path.Combine(language, "notepad.exe.mui"), Path.Combine(Directory.CreateDirectory(Path.Combine(folder, Path.GetFileName(language))).FullName, "NovaProbe.exe.mui"));
        Process? probe = null;
        try
        {
            await WpfHost.Run(async () =>
            {
                using var shell = new NovaShell(paths, safeMode: true, Dispatcher.CurrentDispatcher, values: new MemoryValues());
                Assert.False(shell.Usage.IsCounting);
                shell.Settings.Current.Monitor.CountUsage = true;
                Assert.True(shell.Usage.IsCounting);
                shell.Usage.Pause(true);
                Assert.False(shell.Usage.IsCounting);
                shell.Usage.Pause(false);
                for (var tick = 0; tick < 60; tick++)
                    shell.Usage.Count("NovaProbe");
                Assert.True(File.Exists(paths.Usage));

                probe = Process.Start(new ProcessStartInfo(program) { UseShellExecute = false })!;
                var shown = await WpfHost.Until(() => WindowList.Snapshot().Any(window => program.Equals(window.ExePath, StringComparison.OrdinalIgnoreCase)));
                Assert.SkipUnless(shown, "Das Probeprogramm zeigt hier kein Fenster");
                shell.OpenTool(NovaTool.Monitor, "usage");
                var window = Application.Current.Windows.OfType<MonitorWindow>().Single();
                ProgramRow? Row() => window.Programs.Items.OfType<ProgramRow>().FirstOrDefault(row => row.Name == "NovaProbe");
                Assert.True(await WpfHost.Until(() => Row() is not null));
                Assert.Equal((UsageVerdict.Used, 5.0), (Row()!.Usage.Verdict, Row()!.Usage.Used.TotalMinutes));
                Assert.True(Row()!.Usage.Memory > 0);

                window.Programs.SelectedItem = window.Programs.Items.OfType<ProgramRow>().Single(row => row.Usage.Verdict == UsageVerdict.Nova);
                Assert.False(window.CloseButton.IsEnabled || window.StartupButton.IsEnabled);
                window.Programs.SelectedItem = Row();
                Assert.True(window.CloseButton.IsEnabled);
                Assert.False(window.StartupButton.IsEnabled);
                await Task.Delay(300);
                InterfaceTests.Save("Nutzung", window);
                window.CloseButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.True(await WpfHost.Until(() => probe.HasExited));
                Assert.True(await WpfHost.Until(() => Row() is null));

                shell.Settings.Current.Monitor.CountUsage = false;
                Assert.False(shell.Usage.IsCounting);
                shell.Usage.Clear();
                Assert.False(File.Exists(paths.Usage));
            });
        }
        finally
        {
            if (probe is { HasExited: false })
                probe.Kill();
            probe?.WaitForExit(5000);
            probe?.Dispose();
            Directory.Delete(folder, recursive: true);
        }
    }
}
