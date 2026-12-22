using System.Globalization;
using System.Text;

namespace NovaOS.Core.Search;

// Unscharfer Textvergleich, 0 = kein Treffer
public static class TextMatch
{
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Replace("ß", "ss").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(c));
        return builder.ToString();
    }

    public static int Score(string text, string query)
    {
        var name = Normalize(text);
        var wanted = Normalize(query).Trim();
        if (wanted.Length == 0 || name.Length == 0)
            return 0;
        if (name == wanted)
            return 1000;
        if (name.StartsWith(wanted, StringComparison.Ordinal))
            return 900 - Math.Min(50, name.Length - wanted.Length);

        var words = name.Split([' ', '-', '_', '.', '(', ')', '/', ':', '&'], StringSplitOptions.RemoveEmptyEntries);
        var position = Array.FindIndex(words, word => word.StartsWith(wanted, StringComparison.Ordinal));
        if (position >= 0)
            return 800 - Math.Min(50, position * 10);

        var parts = wanted.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1 && parts.All(part => words.Any(word => word.StartsWith(part, StringComparison.Ordinal))))
            return 750;
        if (wanted.Length > 1 && string.Concat(words.Select(word => word[0])).StartsWith(wanted, StringComparison.Ordinal))
            return 700;
        if (name.Contains(wanted, StringComparison.Ordinal))
            return 600;
        if (parts.Length > 1 && parts.All(part => name.Contains(part, StringComparison.Ordinal)))
            return 550;
        return wanted.Length >= 3 ? Scattered(name, wanted) : 0;
    }

    // Buchstabenfolge mit Lücken
    private static int Scattered(string name, string wanted)
    {
        var index = name.IndexOf(wanted[0]);
        if (index < 0 || (index > 0 && char.IsLetterOrDigit(name[index - 1])))
            return 0;
        var gaps = 0;
        foreach (var c in wanted.Skip(1))
        {
            var next = name.IndexOf(c, index + 1);
            if (next < 0)
                return 0;
            gaps += next - index - 1;
            index = next;
        }
        return gaps <= wanted.Length ? 400 - gaps * 10 : 0;
    }
}
