using System.IO;
using System.Windows;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Restore;
using NovaOS.Core.Settings;
using NovaOS.Native.Changes;
using NovaOS.Native.Updates;
using NovaOS.Native.Windows;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Desktop;

public partial class App
{
    private static readonly TimeSpan StableAfter = TimeSpan.FromMinutes(10);
    private readonly ErrorLimit _errors = new(5, TimeSpan.FromMinutes(5));
    private SingleInstance? _instance;
    private SessionGuard? _guard;
    private NovaShell? _shell;
    private NovaPaths? _paths;
    private PasswordDialog? _lock;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = StartOptions.Parse(e.Args);
        if (options.Command is StartCommand.Policies or StartCommand.RestorePoint)
        {
            Shutdown((int)AdminTasks.Run(options));
            return;
        }
        if (options.After is { } previous)
            AppRestart.WaitFor(previous);
        var paths = _paths = NovaPaths.Default();
        if (options.Command == StartCommand.Check)
        {
            await CheckAsync(paths, options.Quiet);
            return;
        }
        _instance = new SingleInstance();

        if (options.Command == StartCommand.Undo)
        {
            Log.Open(paths.Log);
            Shutdown(_instance.IsFirst && Undo(paths) ? 0 : 1);
            return;
        }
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
        DispatcherUnhandledException += OnError;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.Error("Schwerer Fehler", args.ExceptionObject as Exception);
            if (args.IsTerminating && _guard?.MayRestart == true)
                AppRestart.Now();
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Fehler im Hintergrund", args.Exception);
            args.SetObserved();
        };

        _instance.Listen(() => Dispatcher.BeginInvoke(Show), () => Dispatcher.BeginInvoke(Leave));
        if (!Unlock(paths))
        {
            Shutdown();
            return;
        }
        if (options.Command == StartCommand.Reset)
            ResetSettings(paths);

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
            AppRestart.Register();
            WatchStability();
            await _shell.StartAsync(options.Page);
            if (options.After is not null && !safe && _guard.Crashes > 0)
                NovaDialog.Inform(Texts.Get("crash.title"), Texts.Get("crash.info"));
        }
        catch (Exception error)
        {
            Log.Error("Start fehlgeschlagen", error);
            Shutdown(1);
        }
    }

    private void Show()
    {
        if (_lock is not null)
            _lock.Activate();
        else
            _shell?.ToggleLauncher();
    }

    private void Leave()
    {
        if (_shell is not null)
            _shell.Exit();
        else
            Shutdown();
    }

    // Passwort vor dem Start, false = abgebrochen
    private bool Unlock(NovaPaths paths)
    {
        using (var settings = new SettingsStore(paths.Settings))
        {
            Texts.Use(settings.Current.Appearance.Language, System.Globalization.CultureInfo.CurrentUICulture);
            ThemeManager.Apply(settings.Current.Appearance);
        }
        _lock = new PasswordDialog(entered => Access.Matches(entered));
        var unlocked = _lock.ShowDialog() == true;
        _lock = null;
        Log.Info(unlocked ? "Zugang erlaubt" : "Start abgebrochen");
        return unlocked;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shell?.Dispose();
        if (e.ApplicationExitCode == 0)
            _guard?.End();
        _instance?.Dispose();
        Log.Info($"Beendet, Code {e.ApplicationExitCode}");
        if (_guard is not null && e.ApplicationExitCode != 0)
        {
            if (!_guard.MayRestart || !AppRestart.Now())
                MessageBox.Show(Texts.Format("crash.final", Log.FilePath), "NovaOS", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else if (_shell?.RestartArguments is { } arguments)
            AppRestart.Now(arguments);
        if (_shell?.DeleteData == true)
        {
            Log.Close();
            OwnFiles.Delete(_paths!);
        }
        base.OnExit(e);
    }

    // Selbstprüfung ohne Desktop und Dock, auch neben einem laufenden NovaOS
    private async Task CheckAsync(NovaPaths paths, bool quiet)
    {
        try
        {
            using var settings = new SettingsStore(paths.Settings);
            Texts.Use(settings.Current.Appearance.Language, System.Globalization.CultureInfo.CurrentUICulture);
            ThemeManager.Apply(settings.Current.Appearance);
            if (quiet)
            {
                await CheckWindow.WriteAsync(paths.Check);
                Shutdown();
                return;
            }
            var window = new CheckWindow();
            window.Closed += (_, _) => Shutdown();
            window.Show();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Shutdown(1);
        }
    }

    // Nimmt alle Änderungen an Windows zurück, ohne NovaOS zu öffnen
    private static bool Undo(NovaPaths paths)
    {
        Texts.Use(LanguageMode.System, System.Globalization.CultureInfo.CurrentUICulture);
        ThemeManager.Apply(new AppearanceSettings());
        var system = new SystemService(new WindowsValues(), paths);
        var (complete, kept) = system.UndoAll();
        complete &= system.Try(() => system.Startup.SetNova(system.Program, false));
        Log.Info($"Änderungen zurückgenommen: {complete}, beibehalten: {kept}");
        return complete;
    }

    private void WatchStability()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = StableAfter };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _guard?.MarkStable();
        };
        timer.Start();
    }

    // Nach mehreren Fehlern in kurzer Zeit beenden
    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unerwarteter Fehler", e.Exception);
        e.Handled = true;
        if (_errors.Add(DateTime.UtcNow))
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
