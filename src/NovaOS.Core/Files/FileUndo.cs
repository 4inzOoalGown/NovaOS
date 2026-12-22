namespace NovaOS.Core.Files;

public enum FileAction { Move, Rename, Create }

// Paare aus altem und neuem Pfad. Create: neu angelegte Pfade
public sealed record FileStep(FileAction Action, IReadOnlyList<(string From, string To)> Paths);

// Ausgeführte Dateioperationen, jüngste zuletzt
public sealed class FileUndo
{
    private const int Limit = 50;
    private readonly List<FileStep> _steps = [];

    public FileStep? Last => _steps.LastOrDefault();

    public event Action? Changed;

    public void Add(FileStep step)
    {
        if (step.Paths.Count == 0)
            return;
        _steps.Add(step);
        if (_steps.Count > Limit)
            _steps.RemoveAt(0);
        Changed?.Invoke();
    }

    public FileStep? Take()
    {
        if (_steps.Count == 0)
            return null;
        var step = _steps[^1];
        _steps.RemoveAt(_steps.Count - 1);
        Changed?.Invoke();
        return step;
    }

    // Nur eindeutig neu entstandene Ziele
    public static List<(string From, string To)> Created(IEnumerable<(string From, string To)> planned, ISet<string> existedBefore, Func<string, bool> exists) =>
        planned.Where(pair => !existedBefore.Contains(pair.To) && exists(pair.To)).ToList();
}
