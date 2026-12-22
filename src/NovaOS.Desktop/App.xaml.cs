using System.IO;
using System.Windows;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;
using NovaOS.Native.Windows;

namespace NovaOS.Desktop;

public partial class App
{
    private const int MaxErrors = 5;
    private SingleInstance? _instance;
    private SessionGuard? _guard;
    private NovaShell? _shell;
    private int _errors;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = StartOptions.Parse(e.Args);
        var paths = NovaPaths.Default();
        _instance = new SingleInstance();

        if (options.Command == StartCommand.Exit || !_instance.IsFirst)
        {
            if (options.Command == StartCommand.Exit)
                _instance.SignalExit();
            else
                _instance.SignalShow();
            Shutdown();
            return;
        }

        Log.Open(paths.Log);
        Log.Info($"NovaOS {GetType().Assembly.GetName().Version} auf {Environment.OSVersion.VersionString}, Parameter: {string.Join(' ', e.Args)}");
        if (options.Unknown is not null)
            Log.Error($"Unbekannter Parameter: {options.Unknown}");
        if (options.Command == StartCommand.Reset)
            ResetSettings(paths);

        DispatcherUnhandledException += OnError;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Schwerer Fehler", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Fehler im Hintergrund", args.Exception);
            args.SetObserved();
        };

        _guard = new SessionGuard(paths.Session);
        _guard.Begin();
        foreach (var window in _guard.Leftover)
            AppBar.Release((nint)window);
        AppBar.Tracked += (window, reserved) => _guard.SetReserved(window, reserved);
        var safe = options.SafeMode || _guard.SafeModeAdvised;
        if (safe)
            Log.Info("Notfallmodus");
        Backdrop.IsAllowed = !safe && !options.NoGlass;

        try
        {
            _shell = new NovaShell(paths, safe, Dispatcher);
            _instance.Listen(() => Dispatcher.BeginInvoke(_shell.ToggleLauncher), () => Dispatcher.BeginInvoke(_shell.Exit));
            await _shell.StartAsync(options.Page);
        }
        catch (Exception error)
        {
            Log.Error("Start fehlgeschlagen", error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shell?.Dispose();
        if (e.ApplicationExitCode == 0)
            _guard?.End();
        _instance?.Dispose();
        Log.Info($"Beendet, Code {e.ApplicationExitCode}");
        base.OnExit(e);
    }

    // Nach mehreren Fehlern beenden
    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unerwarteter Fehler", e.Exception);
        e.Handled = true;
        if (++_errors >= MaxErrors)
            Shutdown(1);
    }

    private static void ResetSettings(NovaPaths paths)
    {
        try
        {
            if (File.Exists(paths.Settings))
                File.Move(paths.Settings, paths.Settings + ".reset", overwrite: true);
            File.Delete(JsonFile.BackupPath(paths.Settings));
            File.Delete(paths.Session);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Einstellungen nicht zurückgesetzt", error);
        }
    }
}
