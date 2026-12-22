using NovaOS.Core.Settings;

namespace NovaOS.Core.Changes;

public sealed record StoredValue(string Kind, string Data)
{
    public static StoredValue Number(long value) => new("DWord", value.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

// Value null = entfernen
public sealed record ValueChange(string Key, string Name, StoredValue? Value);

// Werte von Windows, null = nicht vorhanden
public interface IValueStore
{
    StoredValue? Read(string key, string name);
    void Write(string key, string name, StoredValue value);
    void Delete(string key, string name);

    void Apply(IReadOnlyList<ValueChange> changes)
    {
        foreach (var change in changes)
        {
            if (change.Value is null)
                Delete(change.Key, change.Name);
            else
                Write(change.Key, change.Name, change.Value);
        }
    }
}

public sealed record ChangeEntry(string Key, string Name, StoredValue? Original, StoredValue? Current, DateTime Time);

// Sichert jeden Originalwert, bevor NovaOS ihn ändert
public sealed class WindowsChanges
{
    private readonly IValueStore _store;
    private readonly string _path;
    private readonly ChangeJournal? _journal;
    private readonly List<ChangeEntry> _entries;

    public WindowsChanges(IValueStore store, string path, ChangeJournal? journal = null)
    {
        (_store, _path, _journal) = (store, path, journal);
        if (!JsonFile.TryRead<List<ChangeEntry>>(path, out var saved))
            JsonFile.TryRead(JsonFile.BackupPath(path), out saved);
        _entries = (saved ?? []).Where(entry => !string.IsNullOrEmpty(entry?.Key) && entry.Name is not null).ToList();
    }

    public IReadOnlyList<ChangeEntry> Entries => _entries;

    public event Action? Changed;

    public StoredValue? Read(string key, string name) => _store.Read(key, name);

    // value null = entfernen
    public void Set(string key, string name, StoredValue? value) => Set([new ValueChange(key, name, value)]);

    public void Set(IReadOnlyList<ValueChange> changes)
    {
        var work = new List<Step>();
        foreach (var change in changes)
        {
            var before = _store.Read(change.Key, change.Name);
            if (before == change.Value)
                continue;
            var old = Find(change.Key, change.Name);
            var known = old?.Current == before ? old : null;
            var entry = new ChangeEntry(change.Key, change.Name, known is null ? before : known.Original, change.Value, DateTime.UtcNow);
            work.Add(new Step(change, before, old, entry.Original == change.Value ? null : entry));
        }
        Run(work);
    }

    // false = seither von anderer Seite geändert
    public bool Restore(string key, string name) => Find(key, name) is { } entry && Restore([entry]).Restored == 1;

    public (int Restored, int Kept) RestoreAll() => Restore(_entries.ToArray());

    public (int Restored, int Kept) Restore(IReadOnlyList<ChangeEntry> entries)
    {
        var work = new List<Step>();
        foreach (var entry in entries)
        {
            var before = _store.Read(entry.Key, entry.Name);
            if (before == entry.Current)
                work.Add(new Step(new ValueChange(entry.Key, entry.Name, entry.Original), before, entry, null));
            else
                _entries.Remove(entry);
        }
        if (work.Count < entries.Count)
            Save();
        Run(work);
        if (work.Count == 0 && entries.Count > 0)
            Changed?.Invoke();
        return (work.Count, entries.Count - work.Count);
    }

    private sealed record Step(ValueChange Change, StoredValue? Before, ChangeEntry? Old, ChangeEntry? New);

    // Erst sichern, dann schreiben. Nicht geschriebene Werte behalten ihren alten Eintrag
    private void Run(List<Step> work)
    {
        if (work.Count == 0)
            return;
        foreach (var step in work.Where(step => step.New is not null))
            Replace(step, step.New);
        Save();
        try
        {
            _store.Apply(work.Select(step => step.Change).ToList());
        }
        catch
        {
            Settle(work, step => _store.Read(step.Change.Key, step.Change.Name) == step.Change.Value);
            throw;
        }
        Settle(work, _ => true);
    }

    private void Settle(List<Step> work, Func<Step, bool> written)
    {
        foreach (var step in work)
        {
            var done = written(step);
            Replace(step, done ? step.New : step.Old);
            if (done)
                _journal?.Add(step.Change.Key, step.Change.Name, step.Before, step.Change.Value);
        }
        Save();
        Changed?.Invoke();
    }

    private void Replace(Step step, ChangeEntry? entry)
    {
        if (Find(step.Change.Key, step.Change.Name) is { } present)
        {
            if (present == entry)
                return;
            _entries.Remove(present);
        }
        if (entry is not null)
            _entries.Add(entry);
    }

    private ChangeEntry? Find(string key, string name) => _entries.Find(entry =>
        entry.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Save() => JsonFile.Write(_path, _entries, keepBackup: true);
}
