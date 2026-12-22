namespace NovaOS.Core.Store;

public sealed record StoreAgreement(string Label, string Text, string Url);

// Programm aus einer Paketquelle oder vom PC, Source leer = nur auf dem PC bekannt
public sealed record StorePackage(string Id, string Name, string Source)
{
    public string? Publisher { get; init; }
    public string? Installed { get; init; }
    public string? Available { get; init; }
    public bool HasUpdate { get; init; }

    public string Key => $"{Source}|{Id}".ToLowerInvariant();
}

public sealed record StoreDetails
{
    public string? Version { get; init; }
    public string? Publisher { get; init; }
    public string? PublisherUrl { get; init; }
    public string? Homepage { get; init; }
    public string? Description { get; init; }
    public string? License { get; init; }
    public string? PrivacyUrl { get; init; }
    public string? NotesUrl { get; init; }
    public string? InstallerType { get; init; }
    public bool NeedsAdministrator { get; init; }
    public bool IsApplicable { get; init; } = true;
    public IReadOnlyList<StoreAgreement> Agreements { get; init; } = [];

    // Hauptprogramm auf dem PC
    public string? Program { get; init; }
}

public sealed record StoreSource(string Id, string Name, string Address)
{
    public bool IsTrusted { get; init; }
    public bool IsPredefined { get; init; }
    public DateTime? Updated { get; init; }
    public IReadOnlyList<StoreAgreement> Agreements { get; init; } = [];

    // false = Bedingungen nicht abrufbar, Quelle bleibt aus
    public bool IsKnown { get; init; } = true;
}

// Unreachable = Namen der Quellen, die nicht geantwortet haben
public sealed record StoreResult(IReadOnlyList<StorePackage> Packages, IReadOnlyList<string> Unreachable, bool IsLimited = false);

public enum JobKind { Install, Update, Remove }

public enum JobStep { Waiting, Downloading, Running, Done, Restart, Failed, Cancelled }

public enum JobFailure { None, Unavailable, NotFound, Policy, Source, Download, Hash, Installer, OtherInstallation, NoInstaller, Agreements, Unknown }

// Fraction null = WinGet nennt keinen Wert
public readonly record struct JobProgress(JobStep Step, double? Fraction);

public readonly record struct JobResult(JobStep Step, JobFailure Failure = JobFailure.None, uint Code = 0);

// WinGet fehlt oder antwortet nicht
public sealed class StoreUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

public interface IPackageSource
{
    Task<StoreResult> SearchAsync(string text, CancellationToken token);
    Task<StoreResult> FindAsync(IReadOnlyList<string> ids, CancellationToken token);
    Task<StoreResult> InstalledAsync(CancellationToken token);
    Task<StoreDetails?> DetailsAsync(StorePackage package, CancellationToken token);
    Task<IReadOnlyList<StoreSource>> SourcesAsync(CancellationToken token);
    Task<JobResult> RunAsync(JobKind kind, StorePackage package, bool agreed, IProgress<JobProgress> progress, CancellationToken token);
}
