using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Settings;
using NovaOS.Desktop;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

// Dauerbetrieb: nichts bleibt nach dem Schließen übrig
public sealed class EnduranceTests
{
    private const int Rounds = 4;

    [Fact]
    public async Task Closed_windows_are_released()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: false, Dispatcher.CurrentDispatcher, values: new MemoryValues());
                shell.Settings.Current.FirstRun = false;
                await shell.StartAsync(null);
                await Idle();
                var actions = new Dictionary<string, Action>
                {
                    ["Einstellungen"] = () => shell.OpenSettings("appearance"),
                    ["Explorer"] = () => shell.OpenTool(NovaTool.Explorer, folder),
                    ["Monitor"] = () => shell.OpenTool(NovaTool.Monitor),
                    ["Store"] = () => shell.OpenTool(NovaTool.Store),
                    ["Update"] = () => shell.OpenTool(NovaTool.Update),
                    ["Spiele"] = () => shell.OpenTool(NovaTool.Gaming),
                    ["Willkommen"] = shell.OpenWelcome,
                    ["Selbstprüfung"] = shell.OpenCheck,
                };
                var kept = new List<string>();
                foreach (var (name, open) in actions)
                {
                    var closed = new List<WeakReference>();
                    for (var round = 0; round < Rounds; round++)
                    {
                        OpenAndClose(open, closed);
                        await Idle();
                    }
                    Assert.Equal(Rounds, closed.Count);
                    var left = await Left(closed);
                    if (left > 1)
                        kept.Add($"{name}: {left} von {closed.Count}");
                }
                Assert.True(kept.Count == 0, string.Join(", ", kept));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Screens_can_be_rebuilt_many_times()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: false, Dispatcher.CurrentDispatcher, values: new MemoryValues());
                shell.Settings.Current.FirstRun = false;
                await shell.StartAsync(null);
                await Idle();
                var dock = shell.Settings.Current.Dock;
                await Rebuild(5);
                var (windows, handles) = (Application.Current.Windows.Count, Handles());
                await Rebuild(25);
                Assert.Equal(windows, Application.Current.Windows.Count);
                Assert.InRange(Handles() - handles, -10_000, 60);

                async Task Rebuild(int times)
                {
                    for (var round = 0; round < times; round++)
                    {
                        dock.Enabled = false;
                        dock.Enabled = true;
                        dock.Edge = (DockEdge)(round % 4);
                        shell.ToggleLauncher();
                        shell.ToggleLauncher();
                        shell.ToggleOverview();
                        await Idle();
                        shell.ToggleOverview();
                        await Idle();
                    }
                }
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OpenAndClose(Action open, List<WeakReference> closed)
    {
        var before = Application.Current.Windows.Cast<Window>().ToHashSet();
        open();
        foreach (var window in Application.Current.Windows.Cast<Window>().Where(window => !before.Contains(window)).ToArray())
        {
            window.UpdateLayout();
            closed.Add(new WeakReference(window));
            window.Close();
        }
    }

    private static async Task<int> Left(List<WeakReference> closed)
    {
        await WpfHost.Until(() =>
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return closed.Count(window => window.IsAlive) <= 1;
        });
        return closed.Count(window => window.IsAlive);
    }

    private static int Handles()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        using var process = Process.GetCurrentProcess();
        return process.HandleCount;
    }

    private static async Task Idle() => await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
}
