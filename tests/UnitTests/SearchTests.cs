using System.Globalization;
using NovaOS.Core.Apps;
using NovaOS.Core.Localization;
using NovaOS.Core.Search;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

[Collection("Sprache")]
public sealed class SearchTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly AppCatalog Catalog = new(
    [
        new("edge", "Microsoft Edge", @"C:\Program Files (x86)\Microsoft\Edge\msedge.exe"),
        new("code", "Visual Studio Code", @"C:\Users\x\AppData\Local\Programs\Code\Code.exe"),
        new("vs", "Visual Studio 2026", @"C:\VS\devenv.exe"),
        new("calc", "Rechner"),
        new("notepad", "Editor", @"C:\Windows\notepad.exe"),
        new("media", "Medienwiedergabe"),
        new("unins", "Uninstall Edge Tools", @"C:\Tools\unins000.exe"),
        new("ue", "Übersetzer"),
    ]);

    public SearchTests() => Texts.Use(LanguageMode.German, German);

    [Theory]
    [InlineData("edge", "Microsoft Edge")]
    [InlineData("EDGE", "Microsoft Edge")]
    [InlineData("vsc", "Visual Studio Code")]
    [InlineData("visual code", "Visual Studio Code")]
    [InlineData("code vis", "Visual Studio Code")]
    [InlineData("rech", "Rechner")]
    [InlineData("notepad", "Editor")]
    [InlineData("uber", "Übersetzer")]
    [InlineData("übers", "Übersetzer")]
    [InlineData("wiedergabe", "Medienwiedergabe")]
    [InlineData("bildschirm", "Anzeige")]
    [InlineData("akzentfarbe", "Darstellung")]
    [InlineData("windows update", "Windows Update")]
    [InlineData("  edge ", "Microsoft Edge")]
    public void Best_result_comes_first(string query, string expected) =>
        Assert.Equal(expected, SearchEngine.Search(query, Catalog)[0].Title);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("qqqqxy")]
    public void Nothing_found(string query) => Assert.Empty(SearchEngine.Search(query, Catalog));

    [Fact]
    public void Frequently_used_apps_win_ties()
    {
        Assert.Equal("Visual Studio 2026", SearchEngine.Search("visual", Catalog)[0].Title);
        Assert.Equal("Visual Studio Code", SearchEngine.Search("visual", Catalog, id => id == "code" ? 5 : 0)[0].Title);
    }

    [Fact]
    public void Uninstallers_rank_last()
    {
        var titles = SearchEngine.Search("edge", Catalog).Where(result => result.Kind == SearchKind.App).Select(result => result.Title);
        Assert.Equal(["Microsoft Edge", "Uninstall Edge Tools"], titles);
    }

    [Fact]
    public void Results_are_limited() => Assert.Equal(3, SearchEngine.Search("e", Catalog, limit: 3).Count);

    [Theory]
    [InlineData("1+1", 2)]
    [InlineData("2+3*4", 14)]
    [InlineData("(2+3)*4", 20)]
    [InlineData("12,5*2", 25)]
    [InlineData("12.5*2", 25)]
    [InlineData("10/4", 2.5)]
    [InlineData("2^3^2", 512)]
    [InlineData("-2^2", -4)]
    [InlineData("2^-1", 0.5)]
    [InlineData("--3+1", 4)]
    [InlineData("200*15%", 30)]
    [InlineData(" 7 - 10 ", -3)]
    [InlineData("6×7", 42)]
    [InlineData("8÷2−1", 3)]
    [InlineData("(1+2", 3)]
    [InlineData("0,1+0,2", 0.3)]
    public void Calculates(string text, double expected)
    {
        Assert.True(Calculator.TryEvaluate(text, out var value));
        Assert.Equal(expected, value, 10);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("-5")]
    [InlineData("1+")]
    [InlineData("1/0")]
    [InlineData("0/0")]
    [InlineData("1+a")]
    [InlineData("1 2+3")]
    [InlineData("1,2,3+1")]
    [InlineData("()")]
    [InlineData("7-zip")]
    [InlineData("1+1)")]
    [InlineData("9^9^9^9")]
    public void Refuses_invalid_input(string text) => Assert.False(Calculator.TryEvaluate(text, out _));

    [Fact]
    public void Refuses_endless_nesting()
    {
        Assert.False(Calculator.TryEvaluate(new string('(', 5000) + "1+1", out _));
        Assert.False(Calculator.TryEvaluate(new string('-', 5000) + "1+1", out _));
    }

    [Theory]
    [InlineData(1234567.5, "1.234.567,5")]
    [InlineData(0.30000000000000004, "0,3")]
    [InlineData(-0.00000000001, "0")]
    [InlineData(1e20, "1E+20")]
    public void Formats_results(double value, string expected) => Assert.Equal(expected, Calculator.Format(value, German));

    [Fact]
    public void Calculation_is_part_of_the_search()
    {
        var result = SearchEngine.Search("1000*2,5", Catalog, culture: German)[0];
        Assert.Equal(SearchKind.Calculation, result.Kind);
        Assert.Equal("2.500", result.Title);
    }
}
