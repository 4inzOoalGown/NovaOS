namespace NovaOS.Core.Changes;

// Open null = Wert entfernen
public sealed record PrivacyValue(string Key, string Name, int Private, int? Open);

public sealed record PrivacyItem(string Id, string Icon, IReadOnlyList<PrivacyValue> Values, bool PrivateWhenMissing = false);

// Von Microsoft dokumentierte Einstellungen des angemeldeten Benutzers
public static class Privacy
{
    private const string Windows = @"Software\Microsoft\Windows\CurrentVersion\";
    private const string Content = Windows + "ContentDeliveryManager";

    public static readonly IReadOnlyList<PrivacyItem> Items =
    [
        new("advertising", "shield", [new(Windows + "AdvertisingInfo", "Enabled", 0, 1)]),
        new("suggestions", "info", [new(Content, "SubscribedContent-338393Enabled", 0, 1), new(Content, "SubscribedContent-353694Enabled", 0, 1), new(Content, "SubscribedContent-353696Enabled", 0, 1)]),
        new("tailored", "user", [new(Windows + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, 1)]),
        new("languages", "globe", [new(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1, 0)]),
        new("launches", "apps", [new(Windows + @"Explorer\Advanced", "Start_TrackProgs", 0, 1)]),
        new("speech", "volume", [new(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0, 1)], PrivateWhenMissing: true),
        new("typing", "edit", [new(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, 0), new(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1, 0)]),
        new("feedback", "bell", [new(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0, null)]),
    ];

    public static bool IsPrivate(WindowsChanges changes, PrivacyItem item) => item.Values.All(value =>
        changes.Read(value.Key, value.Name) is { } current ? current == StoredValue.Number(value.Private) : item.PrivateWhenMissing);

    public static void Set(WindowsChanges changes, PrivacyItem item, bool isPrivate)
    {
        foreach (var value in item.Values)
        {
            if (isPrivate)
            {
                changes.Set(value.Key, value.Name, StoredValue.Number(value.Private));
                continue;
            }
            changes.Restore(value.Key, value.Name);
            if (changes.Read(value.Key, value.Name) == StoredValue.Number(value.Private))
                changes.Set(value.Key, value.Name, value.Open is { } open ? StoredValue.Number(open) : null);
        }
    }
}
