using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Core.Setup;
using NovaOS.UI.Controls;
using NovaOS.UI.Theming;

namespace NovaOS.Installer;

public partial class App
{
    private const int Failed = 1, Refused = 2;
    private Mutex? _single;
    private SetupOptions _options = new();

    public static string LogPath => Path.Combine(Path.GetTempPath(), "NovaOS-Setup.log");

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _options = SetupOptions.Parse(e.Args);
        Log.Open(LogPath);
        var engine = new SetupEngine(SetupPlaces.Default());
        var appearance = engine.Appearance;
        Texts.Use(appearance.Language, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Texts.Culture;
        ThemeManager.Apply(appearance);
        Log.Info($"NovaOS-Setup {GetType().Assembly.GetName().Version} auf {Environment.OSVersion.VersionString}, Parameter: {string.Join(' ', e.Args)}");
        DispatcherUnhandledException += OnError;

        if (_options.Unknown is { } unknown)
        {
            Fail(Texts.Format("setup.unknown", unknown), Refused);
            return;
        }
        if (_options is { Action: SetupAction.Uninstall, IsCopy: false } && engine.Installed is { } installed && Native.Setup.InstalledNova.Same(installed.Folder, engine.Source) && engine.Package is { } package)
        {
            try
            {
                await Task.Run(() => SelfCopy.Start(installed.Folder, package, _options));
                Shutdown();
            }
            catch (Exception error)
            {
                Log.Error("Kopie des Setups nicht gestartet", error);
                Fail(error.Message, Failed);
            }
            return;
        }
        _single = new Mutex(true, @"Local\NovaOS.Setup", out var first);
        if (!first)
        {
            Fail(Texts.Get("setup.open"), Refused);
            return;
        }
        if (_options.Quiet)
        {
            Shutdown(await RunQuiet(engine));
            return;
        }
        ShutdownMode = ShutdownMode.OnLastWindowClose;
        new SetupWindow(engine, _options).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Info($"Setup beendet, Code {e.ApplicationExitCode}");
        if (_options.IsCopy)
            SelfCopy.DeleteLater();
        base.OnExit(e);
    }

    // Ohne Fenster, Ergebnis im Rückgabewert und im Protokoll
    private async Task<int> RunQuiet(SetupEngine engine)
    {
        try
        {
            if (_options.Action == SetupAction.Uninstall)
            {
                if ((_options.Folder ?? engine.Installed?.Folder) is not { } folder || !await engine.RestoreWindowsAsync(folder))
                    return Failed;
                await engine.RemoveAsync(folder, _options.DeleteData);
                return 0;
            }
            var plan = engine.Suggest();
            plan = plan with
            {
                Folder = engine.Installed is null ? _options.Folder ?? plan.Folder : plan.Folder,
                Modules = _options.Profile is { } profile ? SetupProfiles.ModulesOf(profile) : plan.Modules,
                Autostart = _options.Autostart ?? plan.Autostart,
                DesktopLink = _options.DesktopLink ?? plan.DesktopLink,
            };
            if (engine.Check(plan.Folder).FirstOrDefault(check => check.Level == CheckLevel.Problem) is { } problem)
            {
                Log.Error(Texts.Format(problem.Text, problem.Values));
                return Refused;
            }
            await engine.InstallAsync(plan);
            return 0;
        }
        catch (Exception error)
        {
            Log.Error("Setup fehlgeschlagen", error);
            return Failed;
        }
    }

    private void Fail(string message, int code)
    {
        Log.Error(message);
        if (!_options.Quiet)
            NovaDialog.Inform("NovaOS Setup", message);
        Shutdown(code);
    }

    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Log.Error("Unerwarteter Fehler", e.Exception);
        Fail(e.Exception.Message, Failed);
    }
}
