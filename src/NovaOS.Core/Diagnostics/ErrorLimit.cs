namespace NovaOS.Core.Diagnostics;

// Erkennt gehäufte Fehler in kurzer Zeit
public sealed class ErrorLimit(int count, TimeSpan window)
{
    private readonly Queue<DateTime> _times = [];

    // true = Grenze erreicht
    public bool Add(DateTime now)
    {
        _times.Enqueue(now);
        while (now - _times.Peek() > window)
            _times.Dequeue();
        return _times.Count >= count;
    }
}
