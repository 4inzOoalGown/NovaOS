namespace NovaOS.Core.Monitoring;

// Messreihe fester Länge, null = kein Messwert
public sealed class Series(int capacity)
{
    private readonly Queue<double?> _values = new(capacity);

    public int Capacity => capacity;
    public IReadOnlyCollection<double?> Values => _values;
    public double Peak => _values.Max() ?? 0;

    public void Add(double? value)
    {
        if (_values.Count == capacity)
            _values.Dequeue();
        _values.Enqueue(value);
    }

    // Obergrenze der Achse in runden Schritten
    public static double Scale(double peak, double minimum)
    {
        var scale = minimum;
        while (scale < peak)
            scale *= 2;
        return scale;
    }
}
