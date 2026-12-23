using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Performance;
using NovaOS.Desktop;
using NovaOS.Monitor;
using NovaOS.Native.Monitoring;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

public sealed class BoostTests
{
    [Fact]
    public async Task Chosen_programs_close_and_come_back()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        var editor = CopyEditor(folder, "NovaEditor");
        var hidden = Path.Combine(folder, "NovaHidden.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), hidden);
        try
        {
            await WpfHost.Run(async () =>
            {
                using var background = Process.Start(new ProcessStartInfo(hidden, "/k") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true })!;
                using var window = Process.Start(new ProcessStartInfo(editor) { UseShellExecute = false })!;
                Assert.SkipUnless(await WpfHost.Until(() => ProgramReader.Windows(editor).Count > 0), "Das Probeprogramm zeigt hier kein Fenster");

                var values = new MemoryValues();
                var (old, fast) = (new StoredValue("Guid", Guid.NewGuid().ToString()), Guid.NewGuid().ToString());
                values.Write(PowerKeys.Prefix, PowerKeys.Active, old);
                using var shell = new NovaShell(new NovaPaths(Path.Combine(folder, "daten")), safeMode: true, Dispatcher.CurrentDispatcher, values: values);
                shell.Settings.Current.Gaming.Plan = fast;
                shell.OpenTool(NovaTool.Monitor, "boost");
                var monitor = Application.Current.Windows.OfType<MonitorWindow>().Single();
                BoostRow? Row(string path) => monitor.BoostPrograms.Items.OfType<BoostRow>().FirstOrDefault(row => row.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
                Assert.True(await WpfHost.Until(() => Row(editor) is not null && Row(hidden) is not null));
                Assert.DoesNotContain(monitor.BoostPrograms.Items.OfType<BoostRow>(), row => row.Path == Environment.ProcessPath);
                Row(editor)!.ForAi = true;
                Row(hidden)!.ForAi = true;
                Assert.Empty(shell.Boost.Chosen(BoostKind.Gaming));

                // Ohne Fenster bleibt offen, solange es nicht erlaubt ist
                Click(monitor.AiSwitch, true);
                Assert.Equal((BoostKind.Ai, false), (shell.Gaming.Kind, shell.Gaming.IsModeOn));
                Assert.Equal(fast, values.Read(PowerKeys.Prefix, PowerKeys.Active)!.Data);
                Assert.True(await WpfHost.Until(() => shell.Boost is { IsBusy: false, Result: not null }, 20000));
                var result = shell.Boost.Result!;
                Assert.Equal(["NovaEditor"], result.Closed);
                Assert.Equal(["NovaHidden"], result.Left);
                Assert.True(window.HasExited && !background.HasExited && result.Freed > 0);
                await Task.Delay(400);
                InterfaceTests.Save("Leistungsmodus", monitor);

                Click(monitor.AiSwitch, false);
                Assert.Equal(old, values.Read(PowerKeys.Prefix, PowerKeys.Active));
                Assert.True(await WpfHost.Until(() => !shell.Boost.IsBusy && ProgramReader.Windows(editor).Count > 0));

                shell.Settings.Current.Boost.EndHidden = true;
                shell.Settings.Current.Boost.Reopen = false;
                Click(monitor.AiSwitch, true);
                Assert.True(await WpfHost.Until(() => shell.Boost is { IsBusy: false, Result: not null }, 20000));
                Assert.Equal((2, 0), (shell.Boost.Result!.Closed.Count, shell.Boost.Result.Left.Count));
                Assert.True(background.HasExited);
                Click(monitor.AiSwitch, false);
                await Task.Delay(1000);
                Assert.DoesNotContain(editor, ProcessReader.Paths());
                Assert.Equal(BoostKind.None, shell.Boost.Kind);
            });
        }
        finally
        {
            foreach (var sample in ProcessReader.Read().Where(sample => sample.Path is { } path && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)))
                ProcessReader.End(sample);
            await Task.Delay(300, CancellationToken.None);
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Economy_can_be_switched()
    {
        var supported = OwnProcess.SetEconomy(true);
        Assert.Equal(supported, OwnProcess.SetEconomy(false));
        OwnProcess.FreeMemory();
    }

    internal static string CopyEditor(string folder, string name)
    {
        var program = Path.Combine(folder, name + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "notepad.exe"), program);
        // Ohne Sprachdatei startet der Editor unter Windows nicht
        foreach (var language in Directory.EnumerateDirectories(Environment.SystemDirectory, "??-??").Where(path => File.Exists(Path.Combine(path, "notepad.exe.mui"))))
            File.Copy(Path.Combine(language, "notepad.exe.mui"), Path.Combine(Directory.CreateDirectory(Path.Combine(folder, Path.GetFileName(language))).FullName, name + ".exe.mui"));
        return program;
    }

    private static void Click(ToggleButton button, bool on)
    {
        button.IsChecked = on;
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }
}
