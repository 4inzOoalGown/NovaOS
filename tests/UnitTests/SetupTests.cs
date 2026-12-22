using NovaOS.Core.Restore;
using NovaOS.Core.Settings;
using NovaOS.Core.Setup;

namespace NovaOS.UnitTests;

public sealed class SetupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string At(params string[] parts) => Path.Combine([_root, .. parts]);

    private Package Make(string folder, string version, params (string Path, string Text)[] files)
    {
        foreach (var (path, text) in files)
        {
            var full = At(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }
        var package = Package.Create(At(folder), version);
        package.Write(At(folder));
        return package;
    }

    private static readonly (string, string)[] First = [("NovaOS.exe", "eins"), ("lib/a.dll", "a"), ("lib/alt/b.dll", "b")];

    private string[] Installed() => !Directory.Exists(At("ziel")) ? [] : Directory.EnumerateFiles(At("ziel"), "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(At("ziel"), path).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void Installs_updates_and_removes_only_own_files()
    {
        var one = Make("eins", "1.0.0", First);
        var installer = new PackageInstaller(At("eins"), At("ziel"), one);
        Assert.Equal(3, installer.Run(Token));
        installer.Commit();
        Assert.Equal(["NovaOS.exe", "NovaOS.files.json", "lib/a.dll", "lib/alt/b.dll"], Installed());
        Assert.Empty(Package.Read(At("ziel"))!.Damaged(At("ziel"), token: Token));

        File.WriteAllText(At("ziel", "eigene.txt"), "bleibt");
        var two = Make("zwei", "2.0.0", ("NovaOS.exe", "zwei"), ("lib/a.dll", "a"));
        installer = new PackageInstaller(At("zwei"), At("ziel"), two);
        Assert.Equal(1, installer.Run(Token));
        installer.Commit();
        Assert.Equal(["NovaOS.exe", "NovaOS.files.json", "eigene.txt", "lib/a.dll"], Installed());
        Assert.False(Directory.Exists(At("ziel", "lib", "alt")));
        Assert.Equal("2.0.0", Package.Read(At("ziel"))!.Version);

        Assert.Empty(PackageInstaller.Delete(At("ziel"), two));
        Assert.Equal(["eigene.txt"], Installed());
    }

    [Fact]
    public void Repairs_damaged_and_missing_files()
    {
        var package = Make("paket", "1.0.0", First);
        var installer = new PackageInstaller(At("paket"), At("ziel"), package);
        installer.Run(Token);
        installer.Commit();
        File.WriteAllText(At("ziel", "NovaOS.exe"), "krumm");
        File.Delete(At("ziel", "lib", "a.dll"));
        Assert.Equal(["NovaOS.exe", "lib/a.dll"], package.Damaged(At("ziel"), token: Token).Select(file => file.Path));
        installer = new PackageInstaller(At("paket"), At("ziel"), package);
        Assert.Equal(2, installer.Run(Token));
        installer.Commit();
        Assert.Empty(package.Damaged(At("ziel"), token: Token));
    }

    [Fact]
    public void Rollback_restores_the_previous_version()
    {
        var one = Make("eins", "1.0.0", First);
        var installer = new PackageInstaller(At("eins"), At("ziel"), one);
        installer.Run(Token);
        installer.Commit();
        var before = Installed();
        var two = Make("zwei", "2.0.0", ("NovaOS.exe", "zwei"), ("neu.dll", "n"));
        installer = new PackageInstaller(At("zwei"), At("ziel"), two);
        installer.Run(Token);
        installer.Rollback();
        Assert.Equal(before, Installed());
        Assert.Equal("eins", File.ReadAllText(At("ziel", "NovaOS.exe")));
        Assert.Equal("1.0.0", Package.Read(At("ziel"))!.Version);
        Assert.Empty(one.Damaged(At("ziel"), token: Token));
    }

    [Fact]
    public void A_damaged_package_or_a_cancel_changes_nothing()
    {
        var package = Make("paket", "1.0.0", First);
        File.WriteAllText(At("paket", "lib", "a.dll"), "x");
        Assert.Throws<InvalidDataException>(() => new PackageInstaller(At("paket"), At("ziel"), package).Run(Token));
        Assert.False(Directory.Exists(At("ziel")));

        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Throws<OperationCanceledException>(() => new PackageInstaller(At("paket"), At("ziel"), package).Run(cancel.Token));
        Assert.False(Directory.Exists(At("ziel")));
    }

    [Fact]
    public void A_failure_while_replacing_is_undone()
    {
        var one = Make("eins", "1.0.0", First);
        var installer = new PackageInstaller(At("eins"), At("ziel"), one);
        installer.Run(Token);
        installer.Commit();
        var two = Make("zwei", "2.0.0", ("NovaOS.exe", "zwei"), ("eigene/x.dll", "x"));
        File.WriteAllText(At("ziel", "eigene"), "Datei statt Ordner");
        Assert.ThrowsAny<IOException>(() => new PackageInstaller(At("zwei"), At("ziel"), two).Run(Token));
        Assert.Empty(one.Damaged(At("ziel"), token: Token));
        Assert.Equal("Datei statt Ordner", File.ReadAllText(At("ziel", "eigene")));
        Assert.False(Directory.Exists(At("ziel", PackageInstaller.WorkFolder)));
    }

    [Theory]
    [InlineData("../boese.dll")]
    [InlineData("/etc/boese")]
    [InlineData("C:/Windows/boese.dll")]
    [InlineData("lib\\\\..\\\\boese.dll")]
    [InlineData("lib/../../boese.dll")]
    [InlineData("lib//a.dll")]
    [InlineData(".setup/a.dll")]
    [InlineData("NovaOS.files.json")]
    [InlineData("novaos.EXE")]
    public void Lists_with_forbidden_paths_are_refused(string path)
    {
        var hash = new string('0', 64);
        File.WriteAllText(At(Package.FileName), $$"""{"version":"1.0.0","files":[{"path":"NovaOS.exe","size":1,"hash":"{{hash}}"},{"path":"{{path}}","size":1,"hash":"{{hash}}"}]}""");
        Assert.Null(Package.Read(_root));
    }

    [Fact]
    public void Folders_are_checked()
    {
        FolderProblem Check(string? folder) => SetupChecks.CheckFolder(folder, [At("windows")], [At("daten"), At("paket")]);
        Make("vorhanden", "1.0.0", First);
        Directory.CreateDirectory(At("voll"));
        File.WriteAllText(At("voll", "x.txt"), "");
        Directory.CreateDirectory(At("leer"));
        Assert.Equal(FolderProblem.None, Check(At("neu")));
        Assert.Equal(FolderProblem.None, Check(At("leer")));
        Assert.Equal(FolderProblem.None, Check(At("vorhanden")));
        Assert.Equal(FolderProblem.Occupied, Check(At("voll")));
        Assert.Equal(FolderProblem.Protected, Check(At("windows", "NovaOS")));
        Assert.Equal(FolderProblem.Protected, Check(Path.GetPathRoot(_root)));
        Assert.Equal(FolderProblem.Overlaps, Check(At("daten", "x")));
        Assert.Equal(FolderProblem.Overlaps, Check(At("paket")));
        Assert.Equal(FolderProblem.Invalid, Check("NovaOS"));
        Assert.Equal(FolderProblem.Invalid, Check(@"\\server\freigabe"));
        Assert.Equal(FolderProblem.Invalid, Check(null));
    }

    [Fact]
    public void Requirements_are_checked()
    {
        var good = new SetupFacts(26200, true, false, 1L << 30, 200L << 20, null, "0.8.0-alpha", true);
        Assert.All(SetupChecks.Run(good), check => Assert.Equal(CheckLevel.Good, check.Level));
        CheckLevel Of(SetupFacts facts, string name) => SetupChecks.Run(facts).Single(check => check.Name == name).Level;
        Assert.Equal(CheckLevel.Hint, Of(good with { WindowsBuild = 19045 }, "windows"));
        Assert.Equal(CheckLevel.Problem, Of(good with { WindowsBuild = 18363 }, "windows"));
        Assert.Equal(CheckLevel.Problem, Of(good with { FreeBytes = 250L << 20 }, "space"));
        Assert.Equal(CheckLevel.Problem, Of(good with { PackageIsComplete = false }, "package"));
        Assert.Equal(CheckLevel.Hint, Of(good with { IsX64 = false }, "processor"));
        Assert.Equal(CheckLevel.Hint, Of(good with { IsElevated = true }, "rights"));
        Assert.Equal(CheckLevel.Hint, Of(good with { Installed = "0.9.0-beta" }, "version"));
        Assert.DoesNotContain(SetupChecks.Run(good with { Installed = "0.7.0-alpha" }), check => check.Name == "version");
    }

    [Fact]
    public void Options_are_read()
    {
        var options = SetupOptions.Parse(["--uninstall", "--quiet", "--delete-data", "--folder=C:\\A=B", "--copy"]);
        Assert.Equal((SetupAction.Uninstall, true, true, "C:\\A=B", true, null), (options.Action, options.Quiet, options.DeleteData, options.Folder, options.IsCopy, options.Unknown));
        options = SetupOptions.Parse(["--install", "--profile=gaming", "--autostart", "--no-desktop-link"]);
        Assert.Equal((SetupAction.Install, SetupProfile.Gaming, true, false), (options.Action, options.Profile, options.Autostart, options.DesktopLink));
        Assert.Equal("--profile=custom", SetupOptions.Parse(["--profile=custom"]).Unknown);
        Assert.Equal("--profile=1", SetupOptions.Parse(["--profile=7", "--quiet"]).Unknown?.Replace('7', '1'));
        Assert.Equal("--folder", SetupOptions.Parse(["--folder"]).Unknown);
    }

    [Fact]
    public void Profiles_match_their_modules()
    {
        foreach (var profile in new[] { SetupProfile.Full, SetupProfile.Desktop, SetupProfile.Gaming })
        {
            var modules = SetupProfiles.ModulesOf(profile);
            Assert.Equal(profile, SetupProfiles.Match(modules));
            Assert.True(NovaModules.IsUsable(modules.ToList()));
            Assert.All(NovaModules.All.Where(NovaModules.IsRequired), module => Assert.Contains(module, modules));
        }
        Assert.Equal(SetupProfile.Custom, SetupProfiles.Match(new HashSet<NovaModule> { NovaModule.Dock }));
    }

    [Fact]
    public void Modules_can_be_switched_but_never_all_surfaces()
    {
        var settings = new NovaSettings();
        Assert.Equal(NovaModules.All.Count, NovaModules.Active(settings).Count);
        Assert.False(NovaModules.Set(settings, NovaModule.Settings, false));
        Assert.True(NovaModules.Set(settings, NovaModule.Store, false));
        Assert.False(NovaModules.Shows(settings, "novatool:store"));
        Assert.True(NovaModules.Shows(settings, "novatool:monitor"));
        Assert.True(NovaModules.Set(settings, NovaModule.Privacy, false));
        Assert.False(NovaModules.Shows(settings, "nova:privacy"));
        Assert.True(NovaModules.Shows(settings, "ms-settings:privacy"));
        Assert.True(NovaModules.Set(settings, NovaModule.Desktop, false));
        Assert.False(settings.Desktop.Enabled);
        Assert.True(NovaModules.Shows(settings, "nova:desktop"));
        Assert.True(NovaModules.Set(settings, NovaModule.Launcher, false));
        Assert.False(NovaModules.Set(settings, NovaModule.Dock, false));
        Assert.True(settings.Dock.Enabled);

        NovaModules.Apply(settings, SetupProfiles.ModulesOf(SetupProfile.Desktop));
        Assert.True(NovaModules.Active(settings).SetEquals(SetupProfiles.ModulesOf(SetupProfile.Desktop)));

        settings.Modules.Off = [NovaModule.Launcher, NovaModule.Restore, NovaModule.Launcher];
        settings.Desktop.Enabled = settings.Dock.Enabled = false;
        settings.Normalize();
        Assert.Equal([NovaModule.Launcher], settings.Modules.Off);
        Assert.True(settings.Dock.Enabled);
    }

    [Fact]
    public void Modules_are_saved_and_older_settings_have_all()
    {
        var path = At("settings.json");
        File.WriteAllText(path, """{"version":2,"firstRun":false}""");
        using (var store = new SettingsStore(path, snapshots: new SnapshotStore(At("backups"))))
        {
            Assert.Equal(NovaModules.All.Count, NovaModules.Active(store.Current).Count);
            Assert.True(store.Snapshots!.Save(store.Current, SnapshotReason.Setup, DateTime.Now));
            NovaModules.Set(store.Current, NovaModule.Gaming, false);
        }
        using var again = new SettingsStore(path);
        Assert.False(NovaModules.IsOn(again.Current, NovaModule.Gaming));
        Assert.Equal(SnapshotReason.Setup, new SnapshotStore(At("backups")).List().Single().Reason);
    }
}
