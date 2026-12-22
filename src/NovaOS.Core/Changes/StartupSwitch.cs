using NovaOS.Core.Monitoring;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Changes;

public sealed record ParkedStartup(string Name, StartupSource Source, StoredValue? Value, string? File);

// Autostart-Einträge des Benutzers aus- und wieder einschalten
public sealed class StartupSwitch
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", OwnName = "NovaOS";

    private readonly IValueStore _store;
    private readonly string _path, _folder, _parking;
    private readonly ChangeJournal? _journal;
    private readonly List<ParkedStartup> _parked;

    // folder = Autostart-Ordner des Benutzers
    public StartupSwitch(IValueStore store, string path, string folder, string parking, ChangeJournal? journal = null)
    {
        (_store, _path, _folder, _parking, _journal) = (store, path, folder, parking, journal);
        if (!JsonFile.TryRead<List<ParkedStartup>>(path, out var saved))
            JsonFile.TryRead(JsonFile.BackupPath(path), out saved);
        _parked = (saved ?? []).Where(entry => !string.IsNullOrEmpty(entry?.Name)).ToList();
    }

    public IReadOnlyList<ParkedStartup> Parked => _parked;

    public static bool CanSwitch(StartupEntry entry) => entry.Source is StartupSource.UserRegistry or StartupSource.UserFolder;

    // false = nicht mehr vorhanden oder schon ausgeschaltet
    public bool Disable(StartupEntry entry)
    {
        if (!CanSwitch(entry) || _parked.Any(parked => parked.Source == entry.Source && Same(parked.Name, entry.Name)))
            return false;
        if (entry.Source == StartupSource.UserRegistry)
        {
            if (_store.Read(RunKey, entry.Name) is not { } value)
                return false;
            Add(new ParkedStartup(entry.Name, entry.Source, value, null));
            _store.Delete(RunKey, entry.Name);
            _journal?.Add(RunKey, entry.Name, value, null);
            return true;
        }
        var file = Path.GetFileName(entry.Program ?? "");
        var (from, to) = (Path.Combine(_folder, file), Path.Combine(_parking, file));
        if (file.Length == 0 || !File.Exists(from) || File.Exists(to))
            return false;
        Directory.CreateDirectory(_parking);
        Add(new ParkedStartup(entry.Name, entry.Source, null, file));
        File.Move(from, to);
        _journal?.Add(RunKey, entry.Name, FileValue(file), null);
        return true;
    }

    // false = Platz inzwischen belegt
    public bool Enable(ParkedStartup parked)
    {
        if (parked.Source == StartupSource.UserRegistry)
        {
            if (parked.Value is null || _store.Read(RunKey, parked.Name) is not null)
                return false;
            _store.Write(RunKey, parked.Name, parked.Value);
            _journal?.Add(RunKey, parked.Name, null, parked.Value);
        }
        else
        {
            var file = Path.GetFileName(parked.File ?? "");
            var (from, to) = (Path.Combine(_parking, file), Path.Combine(_folder, file));
            if (file.Length == 0 || !File.Exists(from) || File.Exists(to))
                return false;
            File.Move(from, to);
            _journal?.Add(RunKey, parked.Name, null, FileValue(file));
        }
        _parked.Remove(parked);
        Save();
        return true;
    }

    public (int Restored, int Kept) EnableAll()
    {
        var all = _parked.ToArray();
        var restored = all.Count(Enable);
        return (restored, all.Length - restored);
    }

    // NovaOS selbst
    public bool StartsNova(string program) => _store.Read(RunKey, OwnName) is { } value && Same(CommandLine.Program(value.Data) ?? "", program);

    public void SetNova(string program, bool on)
    {
        var before = _store.Read(RunKey, OwnName);
        var after = on ? new StoredValue("String", $"\"{program}\"") : null;
        if (before == after)
            return;
        if (after is not null)
            _store.Write(RunKey, OwnName, after);
        else
            _store.Delete(RunKey, OwnName);
        _journal?.Add(RunKey, OwnName, before, after);
    }

    private void Add(ParkedStartup parked)
    {
        _parked.Add(parked);
        Save();
    }

    private static StoredValue FileValue(string file) => new("File", file);

    private void Save() => JsonFile.Write(_path, _parked, keepBackup: true);

    private static bool Same(string one, string two) => one.Equals(two, StringComparison.OrdinalIgnoreCase);
}
