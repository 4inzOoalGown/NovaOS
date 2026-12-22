using NovaOS.Core.Localization;

namespace NovaOS.Core.Search;

public sealed record SettingLink(string TitleKey, string KeywordsKey, string Target)
{
    public bool IsTool => Target.StartsWith(SettingsIndex.ToolPrefix, StringComparison.Ordinal);
    public bool IsNova => Target.StartsWith(SettingsIndex.NovaPrefix, StringComparison.Ordinal);
    public string Title => Texts.Get(TitleKey);
}

// Seiten der NovaOS- und Windows-Einstellungen für die Suche
public static class SettingsIndex
{
    public const string NovaPrefix = "nova:", ToolPrefix = "novatool:";

    public static readonly IReadOnlyList<SettingLink> Links =
    [
        Tool("explorer"), Tool("monitor"), Tool("gaming"), Tool("store"), Tool("update"), Nova("modules"), Nova("appearance"), Nova("desktop"), Nova("dock"), Nova("windows"), Nova("launcher"), Nova("explorer"), Nova("notifications"), Nova("system"), Nova("control"), Nova("privacy"), Nova("energy"), Nova("clean"), Nova("backup"), Nova("about"),
        Windows("display"), Windows("sound"), Windows("network"), Windows("wifi", "network-wifi"), Windows("bluetooth"),
        Windows("notifications"), Windows("power", "powersleep"), Windows("storage", "storagesense"), Windows("update", "windowsupdate"),
        Windows("apps", "appsfeatures"), Windows("defaults", "defaultapps"), Windows("startup", "startupapps"),
        Windows("privacy"), Windows("mouse", "mousetouchpad"), Windows("keyboard", "typing"), Windows("language", "regionlanguage"),
        Windows("datetime", "dateandtime"), Windows("accounts", "yourinfo"), Windows("printers"), Windows("taskbar"),
        Windows("accessibility", "easeofaccess"), Windows("recovery"), Windows("gaming", "gaming-gamemode"), Windows("security", "windowsdefender"),
    ];

    // Windows-Einstellungen nach Bereichen
    public static readonly IReadOnlyList<(string Key, string[] Names)> Groups =
    [
        ("control.devices", ["display", "sound", "bluetooth", "printers", "mouse", "keyboard"]),
        ("control.network", ["network", "wifi"]),
        ("control.apps", ["apps", "defaults", "startup", "gaming"]),
        ("control.system", ["power", "storage", "notifications", "update", "recovery", "taskbar"]),
        ("control.personal", ["accounts", "language", "datetime", "accessibility"]),
        ("control.security", ["privacy", "security"]),
    ];

    public static SettingLink Link(string name) => Links.First(link => link.TitleKey == $"windows.{name}");

    private static SettingLink Tool(string name) => new($"tool.{name}", $"keywords.tool.{name}", ToolPrefix + name);

    private static SettingLink Nova(string page) => new($"page.{page}", $"keywords.nova.{page}", NovaPrefix + page);

    private static SettingLink Windows(string key, string? uri = null) =>
        new($"windows.{key}", $"keywords.windows.{key}", $"ms-settings:{uri ?? key}");
}
