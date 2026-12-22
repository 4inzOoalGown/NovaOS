using NovaOS.Core.Settings;

namespace NovaOS.Core.Changes;

public sealed record StoredValue(string Kind, string Data)
{
    public static StoredValue Number(long value) => new("DWord", value.ToString(System.Globalization.CultureInfo.InvariantCulture));
}

// Werte von Windows, null = nicht vorhanden
public interface IValueStore
{
    StoredValue? Read(string key, string name);
    void Write(string key, string name, StoredValue value);
    void Delete(string key, string name);
}

public sealed record ChangeEntry(string Key, string Name, StoredValue? Original, StoredValue? Current, DateTime Time);

// Sichert jeden Originalwert, bevor NovaOS ihn ändert
public sealed class WindowsChanges
{
    private readonly IValueStore _store;
    private readonly string _path;
    private readonly List<ChangeEntry> _entries;

    public WindowsChanges(IValueStore store, string path)
    {
        (_store, _path) = (store, path);
        if (!JsonFile.TryRead<List<ChangeEntry>>(path, out var saved))
            JsonFile.TryRead(JsonFile.BackupPath(path), out saved);
        _entries = (saved ?? []).Where(entry => !string.IsNullOrEmpty(entry?.Key) && entry.Name is not null).ToList();
    }

    public IReadOnlyList<ChangeEntry> Entries => _entries;

    public event Action? Changed;

    public StoredValue? Read(string key, string name) => _store.Read(key, name);

    // value null = entfernen
    public void Set(string key, string name, StoredValue? value)
    {
        var current = _store.Read(key, name);
        if (current == value)
            return;
        var index = Find(key, name);
        var known = index >= 0 && _entries[index].Current == current ? _entries[index] : null;
        var entry = new ChangeEntry(key, name, known is null ? current : known.Original, value, DateTime.UtcNow);
        if (index >= 0)
            _entries.RemoveAt(index);
        if (entry.Original != value)
            _entries.Add(entry);
        Save();
        Apply(key, name, value);
        Changed?.Invoke();
    }

    // false = seither von anderer Seite geändert
    public bool Restore(string key, string name)
    {
        var index = Find(key, name);
        if (index < 0)
            return false;
        var entry = _entries[index];
        var untouched = _store.Read(key, name) == entry.Current;
        if (untouched)
            Apply(key, name, entry.Original);
        _entries.RemoveAt(index);
        Save();
        Changed?.Invoke();
        return untouched;
    }

    public (int Restored, int Kept) RestoreAll()
    {
        var all = _entries.ToArray();
        var restored = all.Count(entry => Restore(entry.Key, entry.Name));
        return (restored, all.Length - restored);
    }

    private int Find(string key, string name) => _entries.FindIndex(entry =>
        entry.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Apply(string key, string name, StoredValue? value)
    {
        if (value is null)
            _store.Delete(key, name);
        else
            _store.Write(key, name, value);
    }

    private void Save() => JsonFile.Write(_path, _entries, keepBackup: true);
}
