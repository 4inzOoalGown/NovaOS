using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Win32;
using NovaOS.Core;
using NovaOS.Native.Windows;

namespace NovaOS.IntegrationTests;

public sealed class ProgramTests : IDisposable
{
    private static readonly string Exe = Environment.GetEnvironmentVariable("NOVAOS_EXE") ?? Path.Combine(AppContext.BaseDirectory, "NovaOS.exe");

    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    private readonly List<Process> _started = [];

    public void Dispose()
    {
        foreach (var program in _started)
        {
            try
            {
                program.Kill();
                program.WaitForExit(5000);
            }
            catch (InvalidOperationException)
            {
            }
        }
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Program_starts_and_leaves_windows_unchanged()
    {
        Assert.True(File.Exists(Exe), Exe);
        Assert.SkipWhen(Mutex.TryOpenExisting(@"Local\NovaOS.Instance", out _), "NovaOS läuft bereits");
        var autostart = Autostart();
        var area = Monitors.All().First(monitor => monitor.IsPrimary).WorkArea;

        var password = Environment.GetEnvironmentVariable("NOVAOS_PASSWORD");
        Assert.SkipWhen(string.IsNullOrEmpty(password), "NOVAOS_PASSWORD fehlt");
        Assert.True(Access.Matches(password!), "NOVAOS_PASSWORD ist nicht das richtige Passwort");
        using var program = Start();
        var log = new NovaPaths(_folder).Log;
        await Locked(program);
        await Task.Run(() => Enter(program.MainWindowHandle, password!), TestContext.Current.CancellationToken);
        Assert.True(await WpfHost.Until(() => Read(log).Contains("NovaOS bereit"), 30000), Read(log));
        using (var second = Start("--exit"))
            Assert.True(second.WaitForExit(15000));
        Assert.True(program.WaitForExit(15000));
        Assert.Equal(0, program.ExitCode);

        var text = Read(log);
        Assert.Contains("Beendet, Code 0", text);
        Assert.DoesNotContain("FEHLER", text);
        Assert.Equal(autostart, Autostart());
        Assert.True(await WpfHost.Until(() => Monitors.All().First(monitor => monitor.IsPrimary).WorkArea == area));
    }

    [Fact]
    public async Task Nothing_opens_without_access()
    {
        Assert.SkipWhen(Mutex.TryOpenExisting(@"Local\NovaOS.Instance", out _), "NovaOS läuft bereits");
        var paths = new NovaPaths(_folder);
        using var program = Start("--reset");
        await Locked(program);
        Assert.DoesNotContain("NovaOS bereit", Read(paths.Log));
        Assert.False(File.Exists(paths.Session));
        using (var second = Start("--exit"))
            Assert.True(second.WaitForExit(15000));
        Assert.True(program.WaitForExit(15000));
        Assert.Equal(0, program.ExitCode);
        Assert.DoesNotContain("FEHLER", Read(paths.Log));
    }

    private static async Task Locked(Process program)
    {
        Assert.True(await WpfHost.Until(() =>
        {
            program.Refresh();
            return program.MainWindowHandle != 0;
        }, 30000));
        await Task.Delay(1500, TestContext.Current.CancellationToken);
    }

    // Über die Bedienungshilfen, in Wine über Tastenmeldungen
    private static void Enter(nint window, string password)
    {
        try
        {
            var dialog = AutomationElement.FromHandle(window);
            AutomationElement Part(string id) => dialog.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id));
            ((ValuePattern)Part("Input").GetCurrentPattern(ValuePattern.Pattern)).SetValue(password);
            ((InvokePattern)Part("AcceptButton").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            foreach (var letter in password)
                PostMessage(window, 0x102, letter, 1);
            PostMessage(window, 0x100, 0x0D, 1);
        }
    }

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint window, uint message, nint first, nint second);

    [Fact]
    public void Check_writes_a_report_without_personal_data()
    {
        using var program = Start("--check=quiet");
        Assert.True(program.WaitForExit(60000));
        Assert.Equal(0, program.ExitCode);
        var report = Read(new NovaPaths(_folder).Check);
        Assert.Equal(20, report.Split('\n').Count(line => line.Contains(" ms", StringComparison.Ordinal)));
        Assert.DoesNotContain(Environment.MachineName, report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@":\", report);
        Assert.Equal(["check.txt"], Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName));
    }

    private Process Start(params string[] arguments)
    {
        var start = new ProcessStartInfo(Exe, arguments) { UseShellExecute = false };
        start.Environment[NovaPaths.Override] = _folder;
        var program = Process.Start(start)!;
        _started.Add(Process.GetProcessById(program.Id));
        return program;
    }

    private static string Read(string path)
    {
        if (!File.Exists(path))
            return "";
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd();
    }

    private static string[] Autostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        return key?.GetValueNames().Order().ToArray() ?? [];
    }
}
