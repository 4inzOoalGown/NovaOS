using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Changes;

public sealed record JournalEntry(DateTime Time, string Key, string Name, StoredValue? Before, StoredValue? After);

// Verlauf aller Änderungen an Windows, neueste zuerst
public sealed class ChangeJournal
{
    public const int Limit = 300;

    private readonly string _path;
    private readonly List<JournalEntry> _entries;

    public ChangeJournal(string path)
    {
        _path = path;
        JsonFile.TryRead<List<JournalEntry>>(path, out var saved);
        _entries = (saved ?? []).Where(entry => !string.IsNullOrEmpty(entry?.Key) && entry.Name is not null).Take(Limit).ToList();
    }

    public IReadOnlyList<JournalEntry> Entries => _entries;

    public void Add(string key, string name, StoredValue? before, StoredValue? after)
    {
        _entries.Insert(0, new JournalEntry(DateTime.UtcNow, key, name, before, after));
        if (_entries.Count > Limit)
            _entries.RemoveRange(Limit, _entries.Count - Limit);
        try
        {
            JsonFile.Write(_path, _entries);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Änderungsprotokoll nicht gespeichert", error);
        }
    }
}
