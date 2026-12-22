using System.Diagnostics;
using Microsoft.Win32;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Notifications;
using NovaOS.Core.Settings;
using NovaOS.Core.Windowing;
using NovaOS.Native.Changes;
using NovaOS.Native.Gaming;
using NovaOS.Native.Hardware;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Shell;
using NovaOS.Native.Store;
using NovaOS.Native.Updates;
using NovaOS.Native.Windows;

namespace NovaOS.Native.Diagnostics;

// Prüft die von NovaOS genutzten Schnittstellen, ohne etwas zu ändern
public static class SystemCheck
{
    private const int FirstWindows11 = 22000, TestHotKey = 0x4E60;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly record struct Finding(CheckState State, string Detail = "")
    {
        public static Finding Works(string detail = "") => new(CheckState.Works, detail);
        public static Finding Limited(string key) => new(CheckState.Limited, Texts.Get(key));
        public static Finding Fails(string key) => new(CheckState.Fails, Texts.Get(key));
        public static Finding Count(int count) => count > 0 ? Works(Texts.Format("check.count", count)) : Limited("check.none");
    }

    // Reihenfolge wie im Bericht. window = eigenes Fenster, Aufruf im Oberflächen-Thread
    public static async Task<IReadOnlyList<CheckResult>> RunAsync(nint window, IProgress<CheckResult>? progress = null)
    {
        using var worker = new ShellWorker();
        (string Key, Func<Task<Finding>> Read)[] checks =
        [
            ("windows", () => Now(() => Environment.OSVersion.Version.Build >= FirstWindows11 ? Finding.Works() : Finding.Fails("check.windows.old"))),
            ("glass", () => Now(() => !Backdrop.IsSupported ? Finding.Limited("check.glass.old") : Backdrop.Apply(window, BackdropKind.Mica, true) ? Finding.Works() : Finding.Fails("check.refused"))),
            ("thumbnail", () => Now(() => ReadThumbnail(window))),
            ("monitors", () => Now(() => Monitors.All() is { Count: > 0 } all ? Finding.Works(string.Join(", ", all.Select(Describe))) : Finding.Fails("check.nothing"))),
            ("hotkeys", () => Now(() => ReadHotKeys(window))),
            ("windowlist", () => Now(() => Finding.Works(Texts.Format("check.count", WindowList.Snapshot().Count)))),
            ("apps", () => worker.Run(() => InstalledApps.Load() is { Apps.Count: > 0 } catalog ? Finding.Count(catalog.Apps.Count) : Finding.Fails("check.nothing"))),
            ("index", () => worker.Run(() => FileFinder.QueryIndex("nova", CancellationToken.None) is null ? Finding.Limited("check.index.off") : Finding.Works())),
            ("audio", () => Task.Run(() => AudioVolume.Read() is null ? Finding.Limited("check.none") : Finding.Works())),
            ("radios", async () => Finding.Count((await Radios.ReadAsync()).Count)),
            ("network", () => Task.Run(() => SystemStatus.Network() == NovaOS.Native.Hardware.NetworkKind.None ? Finding.Limited("check.none") : Finding.Works())),
            ("battery", () => Task.Run(() => SystemStatus.Battery() is null ? Finding.Limited("check.none") : Finding.Works())),
            ("counters", () => Task.Run(ReadCountersAsync)),
            ("notifications", () => Task.Run(() => ReadAccess(new WindowsNotifications().Access))),
            ("energy", () => Task.Run(() => PowerPlans.Current() is null ? Finding.Fails("check.nothing") : Finding.Count(PowerPlans.List().Count))),
            ("services", () => Task.Run(() => ServiceReader.Read() is { Count: > 0 } services ? Finding.Count(services.Count) : Finding.Fails("check.nothing"))),
            ("updates", async () =>
            {
                var agent = new WindowsUpdateAgent();
                await agent.StatusAsync();
                await agent.HistoryAsync(1);
                return Finding.Works();
            }),
            ("winget", async () => Finding.Count((await new WinGetSource(_ => true).SourcesAsync(CancellationToken.None)).Count)),
            ("restore", () => Task.Run(ReadRestore)),
            ("gamepad", () => Task.Run(() => new Gamepad().Read(0) is null ? Finding.Limited("check.none") : Finding.Works())),
        ];
        var results = new List<CheckResult>();
        foreach (var (key, read) in checks)
        {
            var result = await RunAsync(key, read);
            results.Add(result);
            progress?.Report(result);
        }
        return results;
    }

    private static async Task<CheckResult> RunAsync(string key, Func<Task<Finding>> read)
    {
        var watch = Stopwatch.StartNew();
        Finding finding;
        try
        {
            finding = await read().WaitAsync(Patience);
        }
        catch (TimeoutException)
        {
            finding = Finding.Fails("check.timeout");
        }
        catch (Exception error)
        {
            Log.Error($"Prüfung {key}", error);
            finding = new Finding(CheckState.Fails, $"{error.GetType().Name} 0x{error.GetBaseException().HResult:X8}");
        }
        return new CheckResult(key, finding.State, finding.Detail, watch.ElapsedMilliseconds);
    }

    private static Task<Finding> Now(Func<Finding> read) => Task.FromResult(read());

    private static string Describe(MonitorInfo monitor) => $"{monitor.Bounds.Width} × {monitor.Bounds.Height} @ {monitor.Scale * 100:0} %";

    private static Finding ReadThumbnail(nint window)
    {
        var source = WindowList.Snapshot().FirstOrDefault(item => !item.IsMinimized && item.Handle != window)?.Handle;
        if (source is not { } handle)
            return Finding.Limited("check.thumbnail.nowindow");
        using var thumbnail = Thumbnail.Create(window, handle);
        return thumbnail?.SourceSize is null ? Finding.Fails("check.refused") : Finding.Works();
    }

    private static Finding ReadHotKeys(nint window)
    {
        if (RunningNova.IsRunning)
            return Finding.Limited("check.hotkeys.running");
        using var keys = new HotKeys(window);
        KeyChord?[] wanted = [KeyChord.Of(LauncherKey.CtrlAltSpace), KeyChord.Of(OverviewKey.CtrlAltW), KeyChord.Of(DockKey.CtrlAltD)];
        return wanted.Select((chord, index) => keys.Set(TestHotKey + index, chord)).ToList().TrueForAll(free => free) ? Finding.Works() : Finding.Limited("check.hotkeys.taken");
    }

    private static async Task<Finding> ReadCountersAsync()
    {
        using var reader = new PerformanceReader();
        await Task.Delay(300);
        reader.Collect();
        return (reader.DiskRead, reader.Gpu) switch
        {
            (null, null) => Finding.Fails("check.nothing"),
            (_, null) => Finding.Limited("check.counters.nogpu"),
            (null, _) => Finding.Limited("check.counters.nodisk"),
            _ => Finding.Works(),
        };
    }

    private static Finding ReadAccess(NotificationAccess access) => access switch
    {
        NotificationAccess.Allowed => Finding.Works(),
        NotificationAccess.Unavailable => Finding.Fails("check.nothing"),
        NotificationAccess.Denied => Finding.Limited("check.notifications.denied"),
        _ => Finding.Limited("check.notifications.ask"),
    };

    // Wert für den Systemschutz des Windows-Laufwerks
    private static Finding ReadRestore()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore");
        return key?.GetValue("RPSessionInterval") is int and > 0 ? Finding.Works() : Finding.Limited("check.restore.off");
    }
}
