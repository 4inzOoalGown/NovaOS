using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Apps;

// Merkt sich lokal, welche Anwendungen gestartet wurden
public sealed class LaunchHistory
{
    private const int MaxEntries = 200;

    public sealed class Entry
    {
        public int Count { get; set; }
        public DateTime Last { get; set; }
    }

    private readonly string _path;
    private readonly Dictionary<string, Entry> _entries;

    public LaunchHistory(string path)
    {
        _path = path;
        JsonFile.TryRead<Dictionary<string, Entry>>(path, out var saved);
        _entries = new(saved ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public void Add(string id, DateTime now)
    {
        if (!_entries.TryGetValue(id, out var entry))
            _entries[id] = entry = new Entry();
        entry.Count++;
        entry.Last = now;
        foreach (var old in _entries.OrderByDescending(pair => pair.Value.Last).Skip(MaxEntries).Select(pair => pair.Key).ToArray())
            _entries.Remove(old);
        Save();
    }

    public void Clear()
    {
        _entries.Clear();
        Save();
    }

    public IEnumerable<string> Recent() => _entries.OrderByDescending(pair => pair.Value.Last).Select(pair => pair.Key);

    public int CountOf(string id) => _entries.TryGetValue(id, out var entry) ? entry.Count : 0;

    private void Save()
    {
        try
        {
            JsonFile.Write(_path, _entries);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Startverlauf nicht gespeichert", error);
        }
    }
}
