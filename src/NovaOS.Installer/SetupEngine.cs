using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Restore;
using NovaOS.Core.Settings;
using NovaOS.Core.Setup;
using NovaOS.Native.Changes;
using NovaOS.Native.Setup;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;

namespace NovaOS.Installer;

// Orte und Dienste, die das Setup verändert. Undo = Änderungen an Windows zurücknehmen
public sealed record SetupPlaces(string StartLink, string DesktopLink, InstalledNova Entry, NovaPaths Data, IValueStore Values, Func<string, Task<bool>> Undo)
{
    public static SetupPlaces Default() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NovaOS.lnk"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "NovaOS.lnk"),
        new InstalledNova(), NovaPaths.Default(), new WindowsValues(), RunUndo);

    private static async Task<bool> RunUndo(string program)
    {
        using var process = Process.Start(new ProcessStartInfo(program, "--undo") { UseShellExecute = false });
        if (process is null)
            return false;
        await process.WaitForExitAsync();
        return process.ExitCode == 0;
    }
}

public sealed record SetupPlan(string Folder, IReadOnlySet<NovaModule> Modules, bool DesktopLink, bool Autostart);

public sealed class SetupException(string key, params object[] values) : Exception(Texts.Format(key, values));

// Installiert, repariert und entfernt NovaOS für den angemeldeten Benutzer
public sealed class SetupEngine(SetupPlaces places)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    // Ordner mit dem Paket
    public string Source { get; set; } = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    public Package? Package => Package.Read(Source);
    public Installation? Installed => places.Entry.Read();
    public bool HasSettings => File.Exists(places.Data.Settings);

    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "NovaOS");

    // Sprache und Aussehen wie in NovaOS
    public AppearanceSettings Appearance
    {
        get
        {
            using var settings = new SettingsStore(places.Data.Settings);
            return settings.Current.Appearance;
        }
    }

    public SetupPlan Suggest()
    {
        var folder = Installed?.Folder;
        using var settings = new SettingsStore(places.Data.Settings);
        return new SetupPlan(folder ?? DefaultFolder, NovaModules.Active(settings.Current), folder is not null && Shortcuts.PointsInto(places.DesktopLink, folder), StartsNova());
    }

    public IReadOnlyList<SetupCheck> Check(string folder)
    {
        var package = Package;
        var complete = package is not null && package.Damaged(Source).Count == 0;
        using var user = WindowsIdentity.GetCurrent();
        return SetupChecks.Run(new SetupFacts(Environment.OSVersion.Version.Build, RuntimeInformation.OSArchitecture == Architecture.X64,
            new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator), FreeBytes(folder),
            package is null || InstalledNova.Same(Source, folder) ? 0 : package.Size, Installed?.Version, package?.Version ?? "", complete));
    }

    public FolderProblem CheckFolder(string folder) => SetupChecks.CheckFolder(folder,
        new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.Startup }
            .Select(Environment.GetFolderPath),
        InstalledNova.IsAt(Installed, folder) ? [places.Data.Root] : [places.Data.Root, Source]);

    public async Task InstallAsync(SetupPlan plan, IProgress<SetupProgress>? progress = null, CancellationToken token = default)
    {
        var package = Package ?? throw new SetupException("setup.check.package.bad");
        if (!NovaModules.IsUsable(plan.Modules.ToList()))
            throw new SetupException("modules.last");
        if (CheckFolder(plan.Folder) is not FolderProblem.None and var problem)
            throw new SetupException($"setup.folder.{problem.ToString().ToLowerInvariant()}");
        var inPlace = InstalledNova.Same(Source, plan.Folder);
        Log.Info($"Installation {package.Version} nach {plan.Folder}, Bestandteile: {string.Join(", ", plan.Modules)}");
        if (!await RunningNova.StopAsync(Patience))
            throw new SetupException("setup.running");
        await Task.Run(() =>
        {
            if (inPlace && package.Damaged(Source, token: token).Count > 0)
                throw new SetupException("setup.check.package.bad");
            var before = Installed;
            var links = (Start: File.Exists(places.StartLink), Desktop: File.Exists(places.DesktopLink));
            var installer = inPlace ? null : new PackageInstaller(Source, plan.Folder, package, progress);
            var count = installer?.Run(token) ?? 0;
            Log.Info($"{count} Dateien geschrieben");
            try
            {
                progress?.Report(new SetupProgress(SetupStep.Register, 0));
                Register(plan, package);
                Configure(plan);
                installer?.Commit();
            }
            catch
            {
                installer?.Rollback();
                if (!links.Start)
                    File.Delete(places.StartLink);
                if (!links.Desktop)
                    File.Delete(places.DesktopLink);
                if (before is null)
                    places.Entry.Delete();
                else if (Package.Read(before.Folder) is { } old)
                    places.Entry.Write(before.Folder, old);
                throw;
            }
            progress?.Report(new SetupProgress(SetupStep.Register, 1));
        }, CancellationToken.None);
        Log.Info("Installation abgeschlossen");
    }

    // false = Windows konnte nicht ganz zurückgestellt werden, es wurde noch nichts gelöscht
    public async Task<bool> RestoreWindowsAsync(string folder)
    {
        if (!await RunningNova.StopAsync(Patience))
            throw new SetupException("setup.running");
        var program = new[] { folder, Source }.Select(place => Path.Combine(place, Package.Program)).FirstOrDefault(File.Exists);
        try
        {
            var complete = program is not null && await places.Undo(program);
            Log.Info($"Windows zurückgestellt: {complete}");
            return complete;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            Log.Error("Zurückstellen fehlgeschlagen", error);
            return false;
        }
    }

    public Task RemoveAsync(string folder, bool deleteData, IProgress<SetupProgress>? progress = null) => Task.Run(async () =>
    {
        var package = Package.Read(folder) ?? throw new SetupException("setup.remove.unknown", folder);
        Log.Info($"Entfernen aus {folder}, Daten löschen: {deleteData}");
        IReadOnlyList<string> left = [];
        for (var attempt = 0; attempt < 20; attempt++)
        {
            left = PackageInstaller.Delete(folder, package, progress);
            if (left.Count == 0)
                break;
            await Task.Delay(500);
        }
        if (left.Count > 0)
            throw new SetupException("setup.remove.left", string.Join('\n', left.Take(5)));
        foreach (var link in new[] { places.StartLink, places.DesktopLink })
            if (Shortcuts.PointsInto(link, folder))
                File.Delete(link);
        places.Entry.Delete();
        if (deleteData && !OwnFiles.Delete(places.Data))
            Log.Info($"Eigene Dateien übrig in {places.Data.Root}");
        progress?.Report(new SetupProgress(SetupStep.Delete, 1));
        Log.Info("Entfernen abgeschlossen");
    });

    private void Register(SetupPlan plan, Package package)
    {
        var program = Path.Combine(plan.Folder, Package.Program);
        places.Entry.Write(plan.Folder, package);
        Shortcuts.Create(places.StartLink, program, "NovaOS");
        if (plan.DesktopLink)
            Shortcuts.Create(places.DesktopLink, program, "NovaOS");
        else if (Shortcuts.PointsInto(places.DesktopLink, plan.Folder))
            File.Delete(places.DesktopLink);
    }

    private void Configure(SetupPlan plan)
    {
        using (var settings = new SettingsStore(places.Data.Settings, snapshots: new SnapshotStore(places.Data.Snapshots)))
        {
            if (HasSettings)
                settings.Snapshots!.Save(settings.Current, SnapshotReason.Setup, DateTime.Now);
            NovaModules.Apply(settings.Current, plan.Modules);
        }
        var program = Path.Combine(plan.Folder, Package.Program);
        if (plan.Autostart || StartsNova())
            Startup().SetNova(program, plan.Autostart);
    }

    private bool StartsNova() => places.Values.Read(StartupSwitch.RunKey, StartupSwitch.OwnName) is not null;

    private StartupSwitch Startup() => new(places.Values, places.Data.Startup, Environment.GetFolderPath(Environment.SpecialFolder.Startup), places.Data.ParkedStartup, new ChangeJournal(places.Data.Journal));

    private static long FreeBytes(string folder)
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 0;
        }
    }
}
