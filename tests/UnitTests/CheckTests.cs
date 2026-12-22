using System.Globalization;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class CheckTests
{
    [Theory]
    [InlineData(LanguageMode.German, "1 funktionieren, 1 nicht vorhanden oder eingeschränkt, 1 fehlgeschlagen", "Lautstärke")]
    [InlineData(LanguageMode.English, "1 working, 1 not present or limited, 1 failed", "Volume")]
    public void Report_lists_every_result(LanguageMode language, string summary, string audio)
    {
        Texts.Use(language, CultureInfo.InvariantCulture);
        CheckResult[] results = [new("windows", CheckState.Works, "", 3), new("audio", CheckState.Limited, "x", 12), new("winget", CheckState.Fails, "COMException 0x80040154", 40)];
        var lines = CheckReport.Format("0.9.0", "Windows 11", new DateTime(2026, 12, 22, 9, 5, 0), results).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Contains("NovaOS 0.9.0", lines);
        Assert.Contains("2026-12-22 09:05", lines);
        Assert.Contains(summary, lines);
        Assert.Contains(lines, line => line.Contains(audio, StringComparison.Ordinal) && line.EndsWith("12 ms  x", StringComparison.Ordinal));
        Assert.EndsWith("COMException 0x80040154", lines[^1]);
        Assert.DoesNotContain("  ", results[0].ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_report_is_possible() => Assert.Contains("NovaOS 1", CheckReport.Format("1", "", default, []));
}
