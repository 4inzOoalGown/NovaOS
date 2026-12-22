using System.ComponentModel;
using System.Text.Json;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Restore;

namespace NovaOS.Core.Settings;

public enum SettingsOrigin { File, Backup, Defaults }

// Lädt, überwacht und speichert die Einstellungen
public sealed class SettingsStore : IDisposable
{
    private readonly Lock _lock = new();
    private readonly Timer _timer;
    private readonly TimeSpan _delay, _retry;
    private bool _pending;

    public SettingsStore(string path, TimeSpan? delay = null, SnapshotStore? snapshots = null)
    {
        FilePath = path;
        Snapshots = snapshots;
        _delay = delay ?? TimeSpan.FromMilliseconds(400);
        _retry = _delay * 75;
        _timer = new Timer(_ => Flush());
        (Current, Origin) = Load(path);
        Watch(Current, attach: true);
    }

    public string FilePath { get; }
    public SnapshotStore? Snapshots { get; }
    public NovaSettings Current { get; private set; }
    public SettingsOrigin Origin { get; }

    // Name der geänderten Eigenschaft, null = alles ersetzt
    public event Action<object?, string?>? Changed;

    public void SaveSoon()
    {
        lock (_lock)
            _pending = true;
        _timer.Change(_delay, Timeout.InfiniteTimeSpan);
    }

    public void Flush()
    {
        lock (_lock)
        {
            if (!_pending)
                return;
            try
            {
                JsonFile.Write(FilePath, Current, keepBackup: true);
                _pending = false;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Log.Error("Einstellungen nicht gespeichert", error);
                _timer.Change(_retry, Timeout.InfiniteTimeSpan);
            }
        }
    }

    public void Export(string path) => JsonFile.Write(path, Current);

    // Wirft bei ungültigen Dateien
    public void Import(string path) =>
        Replace(JsonFile.Read<NovaSettings>(path) ?? throw new JsonException(), SnapshotReason.Import);

    // Wirft bei beschädigten Sicherungen
    public void Restore(Snapshot snapshot) => Replace(SnapshotStore.Read(snapshot), SnapshotReason.Restore);

    public void Reset() => Replace(new NovaSettings { FirstRun = false }, SnapshotReason.Reset);

    public void Dispose()
    {
        Flush();
        _timer.Dispose();
    }

    private void Replace(NovaSettings settings, SnapshotReason reason)
    {
        Snapshots?.Save(Current, reason, DateTime.Now);
        settings.Normalize();
        Watch(Current, attach: false);
        Current = settings;
        Watch(Current, attach: true);
        SaveSoon();
        Changed?.Invoke(null, null);
    }

    private void Watch(NovaSettings settings, bool attach)
    {
        foreach (var section in settings.Sections)
        {
            section.PropertyChanged -= OnChanged;
            if (attach)
                section.PropertyChanged += OnChanged;
        }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs change)
    {
        SaveSoon();
        Changed?.Invoke(sender, change.PropertyName);
    }

    private static (NovaSettings, SettingsOrigin) Load(string path)
    {
        var origin = SettingsOrigin.File;
        if (!JsonFile.TryRead<NovaSettings>(path, out var settings))
        {
            origin = SettingsOrigin.Backup;
            KeepDamagedFile(path);
            if (!JsonFile.TryRead(JsonFile.BackupPath(path), out settings))
                origin = SettingsOrigin.Defaults;
        }
        settings ??= new NovaSettings();
        settings.Normalize();
        return (settings, origin);
    }

    private static void KeepDamagedFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Copy(path, path + ".damaged", overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Beschädigte Einstellungen nicht gesichert", error);
        }
    }
}
