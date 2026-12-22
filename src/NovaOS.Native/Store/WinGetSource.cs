using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Management.Deployment;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Store;

namespace NovaOS.Native.Store;

// Softwareverwaltung über die COM-Schnittstelle von WinGet
public sealed class WinGetSource(Func<StoreSource, bool> isAccepted) : IPackageSource
{
    private const uint SearchLimit = 60;
    private static readonly TimeSpan KeepAgreements = TimeSpan.FromMinutes(15);
    private const int HashMismatch = unchecked((int)0x8A150011);

    private readonly Dictionary<string, (DateTime Read, List<StoreAgreement>? Items)> _agreements = [];

    public Task<StoreResult> SearchAsync(string text, CancellationToken token) => Work(() =>
    {
        var options = WinGetFactory.Find();
        options.ResultLimit = SearchLimit;
        options.Selectors.Add(WinGetFactory.Filter(PackageMatchField.CatalogDefault, PackageFieldMatchOption.ContainsCaseInsensitive, text));
        return Read(options, CompositeSearchBehavior.RemotePackagesFromRemoteCatalogs, token);
    }, token);

    public Task<StoreResult> FindAsync(IReadOnlyList<string> ids, CancellationToken token) => Work(() =>
    {
        if (ids.Count == 0)
            return new StoreResult([], []);
        var found = Read(ById(ids), CompositeSearchBehavior.RemotePackagesFromRemoteCatalogs, token);
        return found with
        {
            Packages = found.Packages.Where(package => ids.Contains(package.Id, StringComparer.OrdinalIgnoreCase))
                .OrderBy(package => ids.ToList().FindIndex(id => id.Equals(package.Id, StringComparison.OrdinalIgnoreCase))).ToList(),
        };
    }, token);

    public Task<StoreResult> InstalledAsync(CancellationToken token) => Work(() =>
        Read(WinGetFactory.Find(), CompositeSearchBehavior.LocalCatalogs, token), token);

    public Task<StoreDetails?> DetailsAsync(StorePackage package, CancellationToken token) => Work(() =>
        Lookup(WinGetFactory.Manager(), package) is { } found ? Details(found) : null, token);

    public Task<IReadOnlyList<StoreSource>> SourcesAsync(CancellationToken token) => Work<IReadOnlyList<StoreSource>>(() =>
        Items(WinGetFactory.Manager().GetPackageCatalogs()).Select(Describe).ToList(), token);

    public async Task<JobResult> RunAsync(JobKind kind, StorePackage package, bool agreed, IProgress<JobProgress> progress, CancellationToken token)
    {
        var (manager, found) = await Work(() =>
        {
            var manager = WinGetFactory.Manager();
            return (manager, Lookup(manager, package));
        }, token);
        if (found is null)
            return new JobResult(JobStep.Failed, JobFailure.NotFound);
        return await Task.Run(() => kind == JobKind.Remove ? Remove(manager, found, progress, token) : Install(manager, found, kind, agreed, progress, token), token);
    }

    private static async Task<JobResult> Install(PackageManager manager, CatalogPackage package, JobKind kind, bool agreed, IProgress<JobProgress> progress, CancellationToken token)
    {
        var options = WinGetFactory.Install();
        options.PackageInstallMode = PackageInstallMode.Default;
        options.AcceptPackageAgreements = agreed;
        options.AllowHashMismatch = false;
        var steps = new Report<InstallProgress>(value => progress.Report(value.State switch
        {
            PackageInstallProgressState.Queued => new(JobStep.Waiting, null),
            PackageInstallProgressState.Downloading => new(JobStep.Downloading, value.BytesRequired > 0 ? (double)value.BytesDownloaded / value.BytesRequired : value.DownloadProgress > 0 ? value.DownloadProgress : null),
            _ => new(JobStep.Running, value.InstallationProgress is > 0 and < 1 ? value.InstallationProgress : null),
        }));
        var operation = kind == JobKind.Update ? manager.UpgradePackageAsync(package, options) : manager.InstallPackageAsync(package, options);
        var result = await operation.AsTask(token, steps);
        if (result.Status == InstallResultStatus.Ok)
            return new JobResult(result.RebootRequired ? JobStep.Restart : JobStep.Done);
        var code = result.InstallerErrorCode != 0 ? result.InstallerErrorCode : (uint)(result.ExtendedErrorCode?.HResult ?? 0);
        if (IsCancelled(code))
            return new JobResult(JobStep.Cancelled);
        return new JobResult(JobStep.Failed, result.Status switch
        {
            _ when result.ExtendedErrorCode?.HResult == HashMismatch => JobFailure.Hash,
            _ when code == 1618 => JobFailure.OtherInstallation,
            InstallResultStatus.BlockedByPolicy => JobFailure.Policy,
            InstallResultStatus.CatalogError or InstallResultStatus.ManifestError => JobFailure.Source,
            InstallResultStatus.DownloadError => JobFailure.Download,
            InstallResultStatus.InstallError => JobFailure.Installer,
            InstallResultStatus.NoApplicableInstallers or InstallResultStatus.NoApplicableUpgrade => JobFailure.NoInstaller,
            InstallResultStatus.PackageAgreementsNotAccepted => JobFailure.Agreements,
            _ => JobFailure.Unknown,
        }, code);
    }

    private static async Task<JobResult> Remove(PackageManager manager, CatalogPackage package, IProgress<JobProgress> progress, CancellationToken token)
    {
        var options = WinGetFactory.Uninstall();
        options.PackageUninstallMode = PackageUninstallMode.Default;
        var steps = new Report<UninstallProgress>(value => progress.Report(value.State == PackageUninstallProgressState.Queued
            ? new(JobStep.Waiting, null)
            : new(JobStep.Running, value.UninstallationProgress is > 0 and < 1 ? value.UninstallationProgress : null)));
        var result = await manager.UninstallPackageAsync(package, options).AsTask(token, steps);
        if (result.Status == UninstallResultStatus.Ok)
            return new JobResult(result.RebootRequired ? JobStep.Restart : JobStep.Done);
        var code = result.UninstallerErrorCode != 0 ? result.UninstallerErrorCode : (uint)(result.ExtendedErrorCode?.HResult ?? 0);
        if (IsCancelled(code))
            return new JobResult(JobStep.Cancelled);
        return new JobResult(JobStep.Failed, result.Status switch
        {
            _ when code == 1618 => JobFailure.OtherInstallation,
            UninstallResultStatus.BlockedByPolicy => JobFailure.Policy,
            UninstallResultStatus.CatalogError or UninstallResultStatus.ManifestError => JobFailure.Source,
            UninstallResultStatus.UninstallError => JobFailure.Installer,
            _ => JobFailure.Unknown,
        }, code);
    }

    // Vom Benutzer im Installationsprogramm oder bei der Rechteabfrage abgebrochen
    private static bool IsCancelled(uint code) => code is 1602 or 1223 or 0x80070642 or 0x800704C7;

    private StoreResult Read(FindPackagesOptions options, CompositeSearchBehavior behavior, CancellationToken token)
    {
        var (catalog, unreachable) = Connect(WinGetFactory.Manager(), behavior);
        token.ThrowIfCancellationRequested();
        var result = catalog.FindPackages(options);
        if (result.Status != FindPackagesResultStatus.Ok)
            throw new StoreUnavailableException($"WinGet-Suche: {result.Status}", result.ExtendedErrorCode);
        var packages = new List<StorePackage>();
        foreach (var match in Items(result.Matches))
        {
            token.ThrowIfCancellationRequested();
            if (Try(() => Convert(match.CatalogPackage)) is { } package)
                packages.Add(package);
        }
        return new StoreResult(packages.DistinctBy(package => package.Key + package.Installed).ToList(), unreachable, result.WasLimitExceeded);
    }

    private static StorePackage Convert(CatalogPackage package)
    {
        var installed = package.InstalledVersion;
        var available = package.DefaultInstallVersion;
        return new StorePackage(package.Id, package.Name, available?.PackageCatalog?.Info?.Name ?? "")
        {
            Publisher = Text(installed?.Publisher),
            Installed = installed is null ? null : installed.Version ?? "",
            Available = Text(available?.Version),
            HasUpdate = installed is not null && package.IsUpdateAvailable,
        };
    }

    private CatalogPackage? Lookup(PackageManager manager, StorePackage package)
    {
        var behavior = package.Installed is null ? CompositeSearchBehavior.RemotePackagesFromRemoteCatalogs : CompositeSearchBehavior.LocalCatalogs;
        var (catalog, _) = Connect(manager, behavior);
        return Match(catalog, ById([package.Id]), package) ?? (package.Installed is null ? null : Match(catalog, WinGetFactory.Find(), package));
    }

    private static CatalogPackage? Match(PackageCatalog catalog, FindPackagesOptions options, StorePackage package)
    {
        var result = catalog.FindPackages(options);
        if (result.Status != FindPackagesResultStatus.Ok)
            throw new StoreUnavailableException($"WinGet-Suche: {result.Status}", result.ExtendedErrorCode);
        var matches = Items(result.Matches).Select(match => match.CatalogPackage).Where(found => found.Id.Equals(package.Id, StringComparison.OrdinalIgnoreCase)
            && (found.DefaultInstallVersion?.PackageCatalog?.Info?.Name ?? "") == package.Source).ToList();
        return matches.FirstOrDefault(found => (found.InstalledVersion?.Version) == package.Installed) ?? (matches.Count == 1 ? matches[0] : null);
    }

    // Alle erlaubten Quellen zusammen, ausgefallene werden ausgelassen
    private (PackageCatalog Catalog, List<string> Unreachable) Connect(PackageManager manager, CompositeSearchBehavior behavior)
    {
        var sources = Items(manager.GetPackageCatalogs()).Where(IsUsable).ToList();
        if (Join(manager, sources, behavior) is { } all)
            return (all, []);
        var working = sources.Where(source => Try(source.Connect)?.Status == ConnectResultStatus.Ok).ToList();
        if (Join(manager, working, behavior) is { } some)
            return (some, sources.Except(working).Select(source => source.Info.Name).ToList());
        throw new StoreUnavailableException("Keine Paketquelle erreichbar");
    }

    private bool IsUsable(PackageCatalogReference source)
    {
        if (Try(() => source.Info.Explicit))
            return false;
        var accepted = isAccepted(Describe(source));
        Try(() => source.AcceptSourceAgreements = accepted);
        return accepted;
    }

    private static PackageCatalog? Join(PackageManager manager, List<PackageCatalogReference> sources, CompositeSearchBehavior behavior)
    {
        if (sources.Count == 0 && behavior != CompositeSearchBehavior.LocalCatalogs)
            return null;
        var options = WinGetFactory.Composite();
        options.CompositeSearchBehavior = behavior;
        foreach (var source in sources)
            options.Catalogs.Add(source);
        var result = manager.CreateCompositePackageCatalog(options).Connect();
        if (result.Status == ConnectResultStatus.Ok)
            return result.PackageCatalog;
        Log.Info($"WinGet-Quellen nicht verbunden: {result.Status}");
        return null;
    }

    // Der Microsoft Store fragt seine Bedingungen aus dem Internet ab
    private List<StoreAgreement>? Agreements(PackageCatalogReference source, string id)
    {
        lock (_agreements)
            if (_agreements.TryGetValue(id, out var known) && DateTime.UtcNow - known.Read < (known.Items is null ? KeepAgreements / 15 : KeepAgreements))
                return known.Items;
        var items = Try(() => Items(source.SourceAgreements).Select(item => new StoreAgreement(item.Label ?? "", item.Text ?? "", item.Url ?? "")).ToList());
        lock (_agreements)
            _agreements[id] = (DateTime.UtcNow, items);
        return items;
    }

    private StoreSource Describe(PackageCatalogReference source)
    {
        var info = source.Info;
        var agreements = Agreements(source, info.Id);
        return new StoreSource(info.Id, info.Name, info.Argument)
        {
            IsTrusted = info.TrustLevel == PackageCatalogTrustLevel.Trusted,
            IsPredefined = info.Origin == PackageCatalogOrigin.Predefined,
            Updated = info.LastUpdateTime.Year > 2000 ? info.LastUpdateTime.UtcDateTime : null,
            Agreements = agreements ?? [],
            IsKnown = agreements is not null,
        };
    }

    private static StoreDetails Details(CatalogPackage package)
    {
        var installed = package.InstalledVersion;
        var version = package.DefaultInstallVersion ?? installed;
        var program = installed is null ? null : InstalledPrograms.Program(Items(installed.ProductCodes), Text(installed.GetMetadata(PackageVersionMetadataField.InstalledLocation)));
        var metadata = package.DefaultInstallVersion is null ? null : Try(() => version.GetCatalogPackageMetadata(CultureInfo.CurrentUICulture.Name)) ?? Try(version.GetCatalogPackageMetadata);
        if (metadata is null)
            return new StoreDetails { Version = Text(version?.Version), Publisher = Text(installed?.Publisher), Program = program, InstallerType = Text(installed?.GetMetadata(PackageVersionMetadataField.InstallerType)) };
        var installer = Try(() => version.GetApplicableInstaller(WinGetFactory.Install()));
        return new StoreDetails
        {
            Version = Text(version.Version),
            Publisher = Text(metadata.Publisher),
            PublisherUrl = StoreRules.Link(metadata.PublisherUrl),
            Homepage = StoreRules.Link(metadata.PackageUrl),
            Description = Text(metadata.Description) ?? Text(metadata.ShortDescription),
            License = Text(metadata.License),
            PrivacyUrl = StoreRules.Link(metadata.PrivacyUrl),
            NotesUrl = StoreRules.Link(metadata.ReleaseNotesUrl),
            InstallerType = installer?.InstallerType.ToString(),
            NeedsAdministrator = installer?.ElevationRequirement is ElevationRequirement.ElevationRequired or ElevationRequirement.ElevatesSelf,
            IsApplicable = installer is not null,
            Agreements = Items(metadata.Agreements).Select(item => new StoreAgreement(item.Label ?? "", item.Text ?? "", item.Url ?? "")).ToList(),
            Program = program,
        };
    }

    private static FindPackagesOptions ById(IReadOnlyList<string> ids)
    {
        var options = WinGetFactory.Find();
        foreach (var id in ids)
            options.Selectors.Add(WinGetFactory.Filter(PackageMatchField.Id, PackageFieldMatchOption.EqualsCaseInsensitive, id));
        return options;
    }

    // Aufzählen scheitert über Prozessgrenzen, der Zugriff mit Index nicht
    private static List<T> Items<T>(IReadOnlyList<T>? list)
    {
        var result = new List<T>();
        for (var index = 0; index < (list?.Count ?? 0); index++)
            result.Add(list![index]);
        return result;
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // CsWinRT übersetzt Fehlercodes in verschiedene Ausnahmen
    private static bool IsFromWinGet(Exception error) => error is not (OperationCanceledException or StoreUnavailableException or OutOfMemoryException);

    // Ältere Versionen von WinGet kennen nicht alle Angaben
    private static T? Try<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception error) when (IsFromWinGet(error))
        {
            return default;
        }
    }

    private static async Task<T> Work<T>(Func<T> work, CancellationToken token)
    {
        try
        {
            return await Task.Run(work, token);
        }
        catch (Exception error) when (IsFromWinGet(error))
        {
            throw new StoreUnavailableException(error.Message, error);
        }
    }

    // Meldet sofort, ohne Umweg über einen anderen Thread
    private sealed class Report<T>(Action<T> action) : IProgress<T>
    {
        void IProgress<T>.Report(T value) => action(value);
    }
}
