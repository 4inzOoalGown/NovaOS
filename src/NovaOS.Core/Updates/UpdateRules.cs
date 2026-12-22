using System.Globalization;
using NovaOS.Core.Changes;

namespace NovaOS.Core.Updates;

public sealed record ActiveHours(int Start, int End);

// Vom Benutzer gewählte Regeln, Vorgabe = Windows entscheidet
public sealed record UpdateChoice
{
    public int QualityDays { get; init; }
    public int FeatureDays { get; init; }
    public DateOnly? PausedSince { get; init; }
    public bool NoDrivers { get; init; }
    public bool Notify { get; init; }
    public ActiveHours? Hours { get; init; }
}

// Von Microsoft dokumentierte Richtlinien für Windows Update
public static class UpdateRules
{
    public const string MachinePrefix = "machine:";
    public const string Policies = MachinePrefix + @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", Automatic = Policies + @"\AU";
    public const int MaxQualityDays = 30, MaxFeatureDays = 365, PauseDays = 35, MaxHours = 18;
    private const string DateFormat = "yyyy-MM-dd";

    private const string DeferQuality = "DeferQualityUpdates", QualityPeriod = "DeferQualityUpdatesPeriodInDays", QualityPause = "PauseQualityUpdatesStartTime";
    private const string DeferFeature = "DeferFeatureUpdates", FeaturePeriod = "DeferFeatureUpdatesPeriodInDays", FeaturePause = "PauseFeatureUpdatesStartTime";
    private const string Drivers = "ExcludeWUDriversInQualityUpdate", Options = "AUOptions";
    private const string HoursOn = "SetActiveHours", HoursStart = "ActiveHoursStart", HoursEnd = "ActiveHoursEnd";

    // Alles andere darf mit Administratorrechten nicht geschrieben werden
    private static readonly Dictionary<string, (string Key, int Low, int High)> Allowed = new(StringComparer.Ordinal)
    {
        [DeferQuality] = (Policies, 0, 1), [QualityPeriod] = (Policies, 0, 35), [QualityPause] = (Policies, 0, 0),
        [DeferFeature] = (Policies, 0, 1), [FeaturePeriod] = (Policies, 0, MaxFeatureDays), [FeaturePause] = (Policies, 0, 0),
        [Drivers] = (Policies, 0, 1), [Options] = (Automatic, 2, 7),
        [HoursOn] = (Policies, 0, 1), [HoursStart] = (Policies, 0, 23), [HoursEnd] = (Policies, 0, 23),
    };

    public static IReadOnlyCollection<string> Names => Allowed.Keys;

    public static string? KeyOf(string name) => Allowed.TryGetValue(name, out var rule) ? rule.Key : null;

    public static string? TextOf(string name) => name switch
    {
        DeferQuality or QualityPeriod => "update.quality",
        DeferFeature or FeaturePeriod => "update.feature",
        QualityPause or FeaturePause => "update.pause",
        Drivers => "update.drivers",
        Options => "update.notify",
        HoursOn or HoursStart or HoursEnd => "update.hours",
        _ => null,
    };

    public static bool IsAllowed(ValueChange change)
    {
        if (!Allowed.TryGetValue(change.Name, out var rule) || !rule.Key.Equals(change.Key, StringComparison.OrdinalIgnoreCase))
            return false;
        if (change.Value is not { } value)
            return true;
        if (change.Name is QualityPause or FeaturePause)
            return value.Kind == "String" && DateOf(value) is not null;
        return value.Kind == "DWord" && int.TryParse(value.Data, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= rule.Low && number <= rule.High;
    }

    public static UpdateChoice Read(Func<string, string, StoredValue?> read)
    {
        int? Number(string name) => read(Allowed[name].Key, name) is { Kind: "DWord" } value && int.TryParse(value.Data, out var number) ? number : null;
        DateOnly? Date(string name) => read(Allowed[name].Key, name) is { } value ? DateOf(value) : null;
        var quality = Number(DeferQuality) == 1;
        return new UpdateChoice
        {
            QualityDays = quality ? Number(QualityPeriod) ?? 0 : 0,
            FeatureDays = Number(DeferFeature) == 1 ? Number(FeaturePeriod) ?? 0 : 0,
            PausedSince = quality ? Date(QualityPause) : null,
            NoDrivers = Number(Drivers) == 1,
            Notify = Number(Options) == 2,
            Hours = Number(HoursOn) == 1 && Number(HoursStart) is { } start && Number(HoursEnd) is { } end ? new ActiveHours(start, end) : null,
        };
    }

    // Nur die Werte, die sich durch die neue Wahl ändern
    public static IReadOnlyList<ValueChange> Difference(UpdateChoice before, UpdateChoice after)
    {
        var old = Values(before).ToDictionary(change => change.Name);
        return Values(after).Where(change => old[change.Name] != change).ToList();
    }

    public static DateOnly? PausedUntil(UpdateChoice choice, DateOnly today) =>
        choice.PausedSince is { } since && since.AddDays(PauseDays) is var end && end > today ? end : null;

    public static int Length(ActiveHours hours) => (hours.End - hours.Start + 24) % 24;

    public static bool IsValid(ActiveHours hours) =>
        hours is { Start: >= 0 and <= 23, End: >= 0 and <= 23 } && Length(hours) is >= 1 and <= MaxHours;

    // Übergabe an den Aufruf mit Administratorrechten
    public static string ToText(IEnumerable<ValueChange> changes) =>
        string.Join(';', changes.Select(change => $"{change.Name}={change.Value?.Data ?? "-"}"));

    // null = enthält etwas Unerlaubtes
    public static IReadOnlyList<ValueChange>? FromText(string? text)
    {
        var result = new List<ValueChange>();
        foreach (var part in (text ?? "").Split(';'))
        {
            if (part.Split('=') is not [var name, var data] || KeyOf(name) is not { } key)
                return null;
            var change = new ValueChange(key, name, data == "-" ? null : new StoredValue(name is QualityPause or FeaturePause ? "String" : "DWord", data));
            if (!IsAllowed(change))
                return null;
            result.Add(change);
        }
        return result;
    }

    private static IEnumerable<ValueChange> Values(UpdateChoice choice)
    {
        var since = choice.PausedSince is { } day ? new StoredValue("String", day.ToString(DateFormat, CultureInfo.InvariantCulture)) : null;
        yield return Value(DeferQuality, choice.QualityDays > 0 || since is not null ? 1 : null);
        yield return Value(QualityPeriod, choice.QualityDays > 0 ? choice.QualityDays : null);
        yield return new ValueChange(Policies, QualityPause, since);
        yield return Value(DeferFeature, choice.FeatureDays > 0 || since is not null ? 1 : null);
        yield return Value(FeaturePeriod, choice.FeatureDays > 0 ? choice.FeatureDays : null);
        yield return new ValueChange(Policies, FeaturePause, since);
        yield return Value(Drivers, choice.NoDrivers ? 1 : null);
        yield return Value(Options, choice.Notify ? 2 : null);
        yield return Value(HoursOn, choice.Hours is null ? null : 1);
        yield return Value(HoursStart, choice.Hours?.Start);
        yield return Value(HoursEnd, choice.Hours?.End);
    }

    private static ValueChange Value(string name, int? number) =>
        new(Allowed[name].Key, name, number is { } value ? StoredValue.Number(value) : null);

    private static DateOnly? DateOf(StoredValue value) =>
        DateOnly.TryParseExact(value.Data, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
