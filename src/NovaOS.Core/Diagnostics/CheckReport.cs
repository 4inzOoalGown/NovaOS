using System.Globalization;
using System.Text;
using NovaOS.Core.Localization;

namespace NovaOS.Core.Diagnostics;

// Limited = auf diesem PC nicht vorhanden oder nicht erlaubt
public enum CheckState { Works, Limited, Fails }

public sealed record CheckResult(string Key, CheckState State, string Detail, long Milliseconds)
{
    public string Title => Texts.Get($"check.{Key}");
    public string StateText => Texts.Get($"check.state.{State.ToString().ToLowerInvariant()}");
    public override string ToString() => $"{Title}, {StateText}, {Detail}";
}

// Prüfbericht ohne Namen, Konten und Pfade
public static class CheckReport
{
    public static string Summary(IReadOnlyCollection<CheckResult> results) => Texts.Format("check.summary",
        results.Count(result => result.State == CheckState.Works), results.Count(result => result.State == CheckState.Limited), results.Count(result => result.State == CheckState.Fails));

    public static string Format(string version, string windows, DateTime time, IReadOnlyCollection<CheckResult> results)
    {
        var text = new StringBuilder();
        text.AppendLine(Texts.Get("check.title"));
        text.AppendLine($"NovaOS {version}");
        text.AppendLine(windows);
        text.AppendLine(time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        text.AppendLine(Summary(results));
        text.AppendLine();
        var title = results.Select(result => result.Title.Length).DefaultIfEmpty().Max();
        var state = results.Select(result => result.StateText.Length).DefaultIfEmpty().Max();
        foreach (var result in results)
            text.AppendLine($"{result.StateText.PadRight(state)}  {result.Title.PadRight(title)}  {result.Milliseconds,6} ms  {result.Detail}".TrimEnd());
        return text.ToString();
    }
}
