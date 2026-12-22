using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Settings;
using NovaOS.Core.Setup;
using NovaOS.Desktop;
using NovaOS.Dock;
using NovaOS.Installer;
using NovaOS.Launcher;
using NovaOS.Native.Setup;
using NovaOS.Native.Shell;
using NovaOS.Settings;
using NovaOS.Settings.Pages;
using NovaOS.Store;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

public sealed class SetupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;
    private readonly string _name = "NovaOS-Test-" + Guid.NewGuid().ToString("N");
    private readonly MemoryValues _values = new();
    private readonly List<string> _undone = [];
    private bool _undo = true;

    public void Dispose()
    {
        new InstalledNova(_name).Delete();
        Directory.Delete(_root, recursive: true);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string At(params string[] parts) => Path.Combine([_root, .. parts]);

    private SetupEngine Engine(string version = "0.8.0-alpha")
    {
        var source = At("paket " + version);
        Directory.CreateDirectory(Path.Combine(source, "lib"));
        File.WriteAllText(Path.Combine(source, Package.Program), version);
        File.WriteAllText(Path.Combine(source, Package.Setup), "setup");
        File.WriteAllText(Path.Combine(source, "lib", "a.dll"), "a");
        Package.Create(source, version).Write(source);
        var places = new SetupPlaces(At("Startmenü", "NovaOS.lnk"), At("Desktop", "NovaOS.lnk"), new InstalledNova(_name), new NovaPaths(At("daten")), _values, program =>
        {
            _undone.Add(program);
            return Task.FromResult(_undo);
        });
        return new SetupEngine(places) { Source = source };
    }

    [Fact]
    public async Task Installs_updates_and_uninstalls()
    {
        Assert.SkipWhen(Native.Windows.RunningNova.IsRunning, "NovaOS läuft bereits");
        var engine = Engine();
        var folder = At("Programme", "NovaOS");
        await engine.InstallAsync(new SetupPlan(folder, SetupProfiles.ModulesOf(SetupProfile.Gaming), DesktopLink: true, Autostart: true), token: Token);
        Assert.Equal(new Installation(folder, "0.8.0-alpha"), engine.Installed);
        Assert.True(Shortcuts.PointsInto(At("Startmenü", "NovaOS.lnk"), folder));
        Assert.True(Shortcuts.PointsInto(At("Desktop", "NovaOS.lnk"), folder));
        Assert.Contains(folder, _values.Read(StartupSwitch.RunKey, StartupSwitch.OwnName)!.Data);
        using (var settings = new SettingsStore(At("daten", "settings.json")))
        {
            Assert.True(settings.Current.FirstRun);
            settings.Current.Appearance.Language = LanguageMode.English;
            Assert.True(NovaModules.Active(settings.Current).SetEquals(SetupProfiles.ModulesOf(SetupProfile.Gaming)));
        }
        using (var key = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{_name}"))
            Assert.Equal($"\"{Path.Combine(folder, Package.Setup)}\" --uninstall", key?.GetValue("UninstallString"));

        engine = Engine("0.8.1-alpha");
        Assert.Equal(LanguageMode.English, engine.Appearance.Language);
        var plan = engine.Suggest();
        Assert.Equal((folder, true, true), (plan.Folder, plan.DesktopLink, plan.Autostart));
        await engine.InstallAsync(plan with { DesktopLink = false, Autostart = false }, token: Token);
        Assert.Equal("0.8.1-alpha", engine.Installed?.Version);
        Assert.Equal("0.8.1-alpha", File.ReadAllText(Path.Combine(folder, Package.Program)));
        Assert.False(File.Exists(At("Desktop", "NovaOS.lnk")));
        Assert.Null(_values.Read(StartupSwitch.RunKey, StartupSwitch.OwnName));
        Assert.Single(Directory.GetFiles(At("daten", "backups")));

        File.WriteAllText(Path.Combine(folder, "eigene.txt"), "bleibt");
        Assert.True(await engine.RestoreWindowsAsync(folder));
        Assert.Equal([Path.Combine(folder, Package.Program)], _undone);
        await engine.RemoveAsync(folder, deleteData: true);
        Assert.Null(engine.Installed);
        Assert.False(File.Exists(At("Startmenü", "NovaOS.lnk")));
        Assert.Equal(["eigene.txt"], Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName));
        Assert.False(Directory.Exists(At("daten")));
    }

    [Fact]
    public async Task A_failed_registration_leaves_nothing_behind()
    {
        Assert.SkipWhen(Native.Windows.RunningNova.IsRunning, "NovaOS läuft bereits");
        var engine = Engine();
        File.WriteAllText(At("Startmenü"), "Datei statt Ordner");
        var folder = At("Programme", "NovaOS");
        await Assert.ThrowsAnyAsync<IOException>(() => engine.InstallAsync(new SetupPlan(folder, SetupProfiles.ModulesOf(SetupProfile.Full), false, true), token: Token));
        Assert.Null(engine.Installed);
        Assert.False(Directory.Exists(folder));
        Assert.Null(_values.Read(StartupSwitch.RunKey, StartupSwitch.OwnName));
    }

    [Fact]
    public async Task Window_leads_through_installation_and_removal()
    {
        Assert.SkipWhen(Native.Windows.RunningNova.IsRunning, "NovaOS läuft bereits");
        await WpfHost.Run(async () =>
        {
            Core.Localization.Texts.Use(LanguageMode.German, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
            var engine = Engine();
            var folder = At("Programme", "NovaOS");
            var window = new SetupWindow(engine, new SetupOptions(Folder: folder));
            window.Show();
            Assert.True(await WpfHost.Until(() => window.NextButton.IsEnabled), "Prüfung nicht bestanden");
            await Task.Delay(300);
            InterfaceTests.Save("Setup Prüfung", window);
            StoreTests.Click(window.NextButton);
            await Task.Delay(300);
            InterfaceTests.Save("Setup Umfang", window);
            foreach (var box in window.Modules.Children.OfType<CheckBox>().Where(box => box.IsEnabled))
                StoreTests.Click(box, change: true);
            Assert.False(window.NextButton.IsEnabled);
            StoreTests.Click(window.Profiles.Children.OfType<RadioButton>().Single(choice => (string)choice.Tag == "Desktop"));
            Assert.True(window.NextButton.IsEnabled);
            StoreTests.Click(window.NextButton);
            await Task.Delay(300);
            InterfaceTests.Save("Setup Vorschau", window);
            Assert.False(Directory.Exists(folder));
            StoreTests.Click(window.NextButton);
            Assert.True(await WpfHost.Until(() => window.Heading.Text == "NovaOS ist bereit"), window.Result.Text);
            Assert.Equal(folder, engine.Installed?.Folder);
            await Task.Delay(300);
            InterfaceTests.Save("Setup Fertig", window);
            window.Close();

            _undo = false;
            window = new SetupWindow(engine, new SetupOptions(SetupAction.Uninstall));
            window.Show();
            await Task.Delay(300);
            InterfaceTests.Save("Setup Entfernen", window);
            StoreTests.Answer(accept: false);
            StoreTests.Click(window.NextButton);
            Assert.True(await WpfHost.Until(() => window.Heading.Text == "Nicht abgeschlossen"), window.Heading.Text);
            Assert.NotNull(engine.Installed);
            _undo = true;
            StoreTests.Click(window.NextButton);
            StoreTests.Click(window.NextButton);
            Assert.True(await WpfHost.Until(() => window.Heading.Text == "NovaOS ist entfernt"), window.Result.Text);
            Assert.False(Directory.Exists(folder));
            Assert.True(File.Exists(At("daten", "settings.json")));
            window.Close();
        });
    }

    [Fact]
    public async Task Modules_disappear_everywhere_and_first_steps_can_be_taken()
    {
        await WpfHost.Run(async () =>
        {
            using var shell = new NovaShell(new NovaPaths(At("shell")), safeMode: false, Dispatcher.CurrentDispatcher, values: _values);
            shell.Settings.Current.Appearance.Language = LanguageMode.German;
            await shell.StartAsync(null);
            T Window<T>() where T : Window => Application.Current.Windows.OfType<T>().Single();
            var welcome = Window<WelcomeWindow>();
            await Task.Delay(300);
            for (var step = 0; step < 4; step++)
            {
                Assert.Equal(step, welcome.Steps.Children.Cast<FrameworkElement>().ToList().FindIndex(page => page.IsVisible));
                InterfaceTests.Save($"Ersteinrichtung {step + 1}", welcome);
                StoreTests.Click(welcome.NextButton);
                await Task.Delay(250);
            }
            Assert.Empty(Application.Current.Windows.OfType<WelcomeWindow>());

            shell.OpenTool(NovaTool.Store);
            shell.OpenSettings("modules");
            await Task.Delay(400);
            var settings = Window<SettingsWindow>();
            InterfaceTests.Save("Bestandteile", settings);
            Assert.Equal(12, settings.FindVisualChildren<ModulesPage>().Single().Rows.Children.Count);
            NovaModules.Set(shell.Settings.Current, NovaModule.Store, false);
            NovaModules.Set(shell.Settings.Current, NovaModule.Privacy, false);
            NovaModules.Set(shell.Settings.Current, NovaModule.Launcher, false);
            await Task.Delay(200);
            Assert.Empty(Application.Current.Windows.OfType<StoreWindow>());
            Assert.False(Window<DockWindow>().StartButton.IsVisible);
            settings.ShowPage("privacy");
            await Task.Delay(200);
            Assert.Single(settings.FindVisualChildren<ModulesPage>());
            shell.ToggleLauncher();
            Assert.False(Window<LauncherWindow>().IsVisible);
            NovaModules.Set(shell.Settings.Current, NovaModule.Launcher, true);
            shell.ToggleLauncher();
            Assert.True(Window<LauncherWindow>().IsVisible);
        });
    }
}
