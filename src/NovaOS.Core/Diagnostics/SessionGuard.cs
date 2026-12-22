using NovaOS.Core.Settings;

namespace NovaOS.Core.Diagnostics;

// Erkennt wiederholte Abstürze
public sealed class SessionGuard(string path)
{
    public const int CrashLimit = 2;

    private sealed class State
    {
        public bool Running { get; set; }
        public int Crashes { get; set; }
        public List<long> Reserved { get; set; } = [];
    }

    private State _state = new();

    public int Crashes { get; private set; }
    public bool SafeModeAdvised => Crashes >= CrashLimit;

    // Höchstens bis in den Notfallmodus neu starten
    public bool MayRestart => Crashes < CrashLimit;

    // Verwaister Randplatz nach Absturz
    public IReadOnlyList<long> Leftover { get; private set; } = [];

    public void Begin()
    {
        JsonFile.TryRead<State>(path, out var last);
        Crashes = last is { Running: true } ? last.Crashes + 1 : 0;
        Leftover = last?.Reserved ?? [];
        _state = new State { Running = true, Crashes = Crashes };
        Save();
    }

    public void SetReserved(long window, bool reserved)
    {
        _state.Reserved.Remove(window);
        if (reserved)
            _state.Reserved.Add(window);
        Save();
    }

    // Läuft lange genug, frühere Abstürze zählen nicht mehr
    public void MarkStable()
    {
        Crashes = _state.Crashes = 0;
        Save();
    }

    public void End()
    {
        _state = new State();
        Save();
    }

    private void Save()
    {
        try
        {
            JsonFile.Write(path, _state);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Sitzungsstatus nicht gespeichert", error);
        }
    }
}
