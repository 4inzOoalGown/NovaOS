using System.Globalization;
using NovaOS.Core.Search;

namespace NovaOS.Core.Files;

public sealed record FileEntry(string Path, string Name, bool IsFolder, long Size, DateTime Modified, bool IsHidden = false)
{
    public string Extension => IsFolder ? "" : System.IO.Path.GetExtension(Name).ToLowerInvariant();
}

public enum FileColumn { Name, Modified, Type, Size }

public static class FileList
{
    // null = nicht lesbar
    public static List<FileEntry>? Read(string folder, bool hidden)
    {
        try
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = hidden ? 0 : FileAttributes.Hidden | FileAttributes.System };
            return new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options).Select(Create).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static FileEntry Create(FileSystemInfo info) => new(info.FullName, info.Name, info is DirectoryInfo, info is FileInfo { Exists: true } file ? file.Length : 0,
        info.LastWriteTime, (info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0);

    // Ordner immer zuerst
    public static List<FileEntry> Arrange(IEnumerable<FileEntry> entries, string filter, FileColumn column, bool descending)
    {
        var wanted = TextMatch.Normalize(filter).Trim();
        var shown = entries.Where(entry => wanted.Length == 0 || TextMatch.Normalize(entry.Name).Contains(wanted, StringComparison.Ordinal));
        Comparison<FileEntry> compare = column switch
        {
            FileColumn.Modified => (one, two) => one.Modified.CompareTo(two.Modified),
            FileColumn.Type => (one, two) => string.CompareOrdinal(one.Extension, two.Extension),
            FileColumn.Size => (one, two) => one.Size.CompareTo(two.Size),
            _ => (one, two) => NaturalOrder.Compare(one.Name, two.Name),
        };
        var result = shown.ToList();
        result.Sort((one, two) =>
        {
            if (one.IsFolder != two.IsFolder)
                return one.IsFolder ? -1 : 1;
            var order = compare(one, two);
            if (order == 0)
                return NaturalOrder.Compare(one.Name, two.Name);
            return descending ? -order : order;
        });
        return result;
    }
}

// Zahlen nach Wert: Bild 2 vor Bild 10
public static class NaturalOrder
{
    public static int Compare(string one, string two)
    {
        var (a, b) = (0, 0);
        while (a < one.Length && b < two.Length)
        {
            var digits = char.IsAsciiDigit(one[a]);
            var (first, second) = (Part(one, ref a, digits), Part(two, ref b, char.IsAsciiDigit(two[b])));
            int order;
            if (digits && char.IsAsciiDigit(second[0]))
            {
                var (x, y) = (first.TrimStart('0'), second.TrimStart('0'));
                order = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
            }
            else
                order = string.Compare(first, second, CultureInfo.CurrentCulture, CompareOptions.IgnoreCase);
            if (order != 0)
                return order;
        }
        return (one.Length - a).CompareTo(two.Length - b) is not 0 and var rest ? rest : string.CompareOrdinal(one, two);
    }

    private static string Part(string text, ref int index, bool digits)
    {
        var start = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]) == digits)
            index++;
        return text[start..index];
    }
}

public static class FileText
{
    public static string Size(long bytes, CultureInfo culture)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var (value, unit) = ((double)bytes, 0);
        while (value >= 1024 && unit < units.Length - 1)
            (value, unit) = (value / 1024, unit + 1);
        return value.ToString(unit == 0 || value >= 100 ? "0" : "0.0", culture) + " " + units[unit];
    }

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static bool IsValidName(string name) =>
        name.Length is > 0 and <= 255 && name.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) < 0 && !name.Any(char.IsControl)
        && !name.EndsWith('.') && !name.EndsWith(' ') && !name.StartsWith(' ') && !Reserved.Contains(name.Split('.')[0]);

    // Freier Name nach dem Muster „Name (2)“
    public static string FreePath(string folder, string name, Func<string, bool>? exists = null)
    {
        exists ??= System.IO.Path.Exists;
        var (stem, extension) = (System.IO.Path.GetFileNameWithoutExtension(name), System.IO.Path.GetExtension(name));
        var path = System.IO.Path.Combine(folder, name);
        for (var number = 2; exists(path); number++)
            path = System.IO.Path.Combine(folder, $"{stem} ({number}){extension}");
        return path;
    }

    // Teile eines Pfads für die Adressleiste
    public static List<(string Name, string Path)> Crumbs(string path)
    {
        var result = new List<(string, string)>();
        for (var current = path; !string.IsNullOrEmpty(current); current = System.IO.Path.GetDirectoryName(current))
            result.Insert(0, (System.IO.Path.GetFileName(current.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : current.TrimEnd('\\'), current));
        return result;
    }
}

// Zurück und vorwärts
public sealed class FolderHistory
{
    private readonly List<string> _items = [];
    private int _index = -1;

    public bool CanGoBack => _index > 0;
    public bool CanGoForward => _index < _items.Count - 1;

    public void Add(string path)
    {
        if (_index >= 0 && _items[_index].Equals(path, StringComparison.OrdinalIgnoreCase))
            return;
        _items.RemoveRange(_index + 1, _items.Count - _index - 1);
        _items.Add(path);
        _index++;
    }

    public string? Back() => CanGoBack ? _items[--_index] : null;

    public string? Forward() => CanGoForward ? _items[++_index] : null;
}
