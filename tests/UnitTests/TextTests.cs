using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NovaOS.Core.Localization;
using NovaOS.Core.Search;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

[Collection("Sprache")]
public sealed partial class TextTests
{
    private static readonly string Source = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "src"));

    [Fact]
    public void Both_languages_have_the_same_keys() =>
        Assert.Equal(Texts.All("de").Keys.Order(), Texts.All("en").Keys.Order());

    [Fact]
    public void No_text_is_empty() =>
        Assert.All(new[] { "de", "en" }.SelectMany(Texts.All), pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value), pair.Key));

    [Fact]
    public void Placeholders_match() =>
        Assert.All(Texts.All("de"), pair => Assert.Equal(Slots(pair.Value), Slots(Texts.All("en")[pair.Key])));

    [Fact]
    public void Every_key_used_in_xaml_exists()
    {
        var keys = Files("*.xaml").SelectMany(file => XamlKey().Matches(File.ReadAllText(file))).Select(match => match.Groups[1].Value).ToHashSet();
        Assert.True(keys.Count > 80);
        Assert.DoesNotContain(keys, key => !Texts.All("de").ContainsKey(key));
    }

    [Fact]
    public void Every_key_used_in_code_exists()
    {
        var keys = Files("*.cs").SelectMany(file => CodeKey().Matches(File.ReadAllText(file))).Select(match => match.Groups[1].Value).ToHashSet();
        Assert.True(keys.Count > 40);
        Assert.DoesNotContain(keys, key => !Texts.All("de").ContainsKey(key));
    }

    [Fact]
    public void Every_setting_link_has_a_title_and_keywords() =>
        Assert.All(SettingsIndex.Links, link =>
        {
            Assert.True(Texts.All("de").ContainsKey(link.TitleKey), link.TitleKey);
            Assert.True(Texts.All("de").ContainsKey(link.KeywordsKey), link.KeywordsKey);
        });

    [Theory]
    [InlineData(LanguageMode.German, "en-US", "Einstellungen", "de-DE")]
    [InlineData(LanguageMode.English, "de-DE", "Settings", "en-US")]
    [InlineData(LanguageMode.System, "de-AT", "Einstellungen", "de-AT")]
    [InlineData(LanguageMode.System, "fr-FR", "Settings", "en-US")]
    [InlineData(LanguageMode.English, "en-GB", "Settings", "en-GB")]
    public void Language_can_be_chosen(LanguageMode mode, string system, string expected, string culture)
    {
        Texts.Use(mode, CultureInfo.GetCultureInfo(system));
        Assert.Equal(expected, Texts.Get("settings.title"));
        Assert.Equal(culture, Texts.Culture.Name);
    }

    [Fact]
    public void Missing_keys_are_visible() => Assert.Equal("[gibt.es.nicht]", Texts.Get("gibt.es.nicht"));

    private static IEnumerable<string> Files(string pattern) => Directory.EnumerateFiles(Source, pattern, SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    private static IEnumerable<string> Slots(string text) => Slot().Matches(text).Select(match => match.Groups[1].Value).Distinct().Order();

    private static string Here([CallerFilePath] string path = "") => path;

    [GeneratedRegex(@"\{ui:T ([\w.]+)\}")]
    private static partial Regex XamlKey();

    [GeneratedRegex(@"Texts\.(?:Get|Format)\(""([\w.]+)""")]
    private static partial Regex CodeKey();

    [GeneratedRegex(@"\{(\d)")]
    private static partial Regex Slot();
}
