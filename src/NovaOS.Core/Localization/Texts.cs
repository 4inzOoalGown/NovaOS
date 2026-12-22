using System.Globalization;
using System.Reflection;
using System.Text.Json;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Localization;

// Texte der Oberfläche, de.json und en.json
public static class Texts
{
    private static readonly Dictionary<string, Dictionary<string, string>> Languages = new()
    {
        ["de"] = Load("de"),
        ["en"] = Load("en"),
    };

    private static Dictionary<string, string> _active = Languages["de"];

    public static event Action? Changed;

    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("de-DE");

    public static IReadOnlyDictionary<string, string> All(string language) => Languages[language];

    public static string Get(string key) =>
        _active.GetValueOrDefault(key) ?? Languages["en"].GetValueOrDefault(key) ?? $"[{key}]";

    public static string Format(string key, params object?[] values) => string.Format(Culture, Get(key), values);

    public static void Use(LanguageMode mode, CultureInfo system)
    {
        var german = mode == LanguageMode.German || (mode == LanguageMode.System && system.TwoLetterISOLanguageName == "de");
        _active = Languages[german ? "de" : "en"];
        // Region des Systems behalten, wenn die Sprache passt
        Culture = system.TwoLetterISOLanguageName == (german ? "de" : "en")
            ? system
            : CultureInfo.GetCultureInfo(german ? "de-DE" : "en-US");
        Changed?.Invoke();
    }

    private static Dictionary<string, string> Load(string language)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{language}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
