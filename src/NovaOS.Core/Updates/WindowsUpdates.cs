namespace NovaOS.Core.Updates;

public enum UpdateKind { Security, Definition, Quality, Feature, Driver, Other }

public enum UpdateOutcome { Installed, InstalledWithErrors, Failed, Aborted, Unknown }

public sealed record UpdateItem(string Id, string Title, UpdateKind Kind)
{
    public bool IsOptional { get; init; }
    public bool IsDownloaded { get; init; }
    public bool NeedsRestart { get; init; }
    public long Size { get; init; }
    public string? Article { get; init; }
    public string? Severity { get; init; }
    public string? Description { get; init; }
    public string? Link { get; init; }
    public string? Maker { get; init; }
    public DateTime? Published { get; init; }
}

public sealed record UpdateRecord(string Title, DateTime Time, UpdateOutcome Outcome, bool IsRemoval, int Code);

// Zeiten in UTC, null = unbekannt
public sealed record UpdateStatus(bool NeedsRestart, DateTime? LastSearch, DateTime? LastInstall);

public sealed class UpdateException(int code, Exception? inner = null) : Exception($"0x{code:X8}", inner)
{
    public int Code { get; } = code;
}

public interface IUpdateSource
{
    Task<IReadOnlyList<UpdateItem>> SearchAsync();
    Task<IReadOnlyList<UpdateRecord>> HistoryAsync(int count);
    Task<UpdateStatus> StatusAsync();
}

// Einordnung nach den veröffentlichten Kategorien von Microsoft
public static class UpdateKinds
{
    private const string Security = "0fa1201d-4330-4fa8-8ae9-b877473b6441", Definition = "e0789628-ce08-4437-be74-2495b842f43b";
    private const string Drivers = "ebfc1fc5-71a4-4f7b-9aca-3b9a503104a0", Upgrades = "3689bdc8-b205-4af4-8d4d-a63924c5e9d5";
    private const string Critical = "e6cf1350-c01b-414d-a61f-263d14d133b4", Updates = "cd5ffd1e-e932-4e3a-bf74-18bf0b1bbd83", Rollups = "28bc880e-0592-4cbf-8f95-c79b17911d5f";

    public static UpdateKind Of(bool isDriver, IReadOnlyCollection<string> categories, string? severity)
    {
        bool Has(string id) => categories.Contains(id, StringComparer.OrdinalIgnoreCase);
        return isDriver || Has(Drivers) ? UpdateKind.Driver
            : Has(Security) || !string.IsNullOrEmpty(severity) ? UpdateKind.Security
            : Has(Definition) ? UpdateKind.Definition
            : Has(Upgrades) ? UpdateKind.Feature
            : Has(Critical) || Has(Updates) || Has(Rollups) ? UpdateKind.Quality
            : UpdateKind.Other;
    }

    // Textschlüssel zu häufigen Fehlern
    public static string Reason(int code) => unchecked((uint)code) switch
    {
        0x8024402C or 0x80072EE7 or 0x80072EE2 or 0x80072EFD or 0x80072EFE or 0x80240438 or 0x8024401C => "update.error.offline",
        0x80070422 or 0x8024002E => "update.error.disabled",
        0x80240016 or 0x8024000B => "update.error.busy",
        0x80040154 or 0x80004001 => "update.error.missing",
        _ => "update.error.other",
    };
}
