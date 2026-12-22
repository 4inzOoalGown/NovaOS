namespace NovaOS.Core.Gaming;

public sealed record GameSample(double? Cpu, double? Gpu, double? Memory);

// Spielrunde vom Erkennen bis zum Ende
public sealed class GameTracker(TimeSpan interval)
{
    private const int MissesUntilEnd = 2;

    private DateTime _start, _seen;
    private TimeSpan _time;
    private int _misses;
    private readonly List<GameSample> _samples = [];

    public Game? Current { get; private set; }

    public event Action<Game>? Started;
    public event Action<Game, TimeSpan>? Played;
    public event Action<Game, GameSession>? Ended;

    public void Update(Game? running, GameSample? sample, DateTime now)
    {
        if (Current is { } current)
        {
            if (running?.Id == current.Id)
            {
                // Standby zählt nicht als Spielzeit
                var step = now - _seen;
                if (step > TimeSpan.Zero && step <= interval * 3)
                {
                    _time += step;
                    Played?.Invoke(current, step);
                }
                (_seen, _misses) = (now, 0);
                if (sample is not null)
                    _samples.Add(sample);
                return;
            }
            if (running is null && ++_misses < MissesUntilEnd)
                return;
            End();
        }
        if (running is null)
            return;
        (Current, _start, _seen, _time, _misses) = (running, now, now, TimeSpan.Zero, 0);
        _samples.Clear();
        Started?.Invoke(running);
    }

    public void End()
    {
        if (Current is not { } game)
            return;
        Current = null;
        Ended?.Invoke(game, new GameSession(_start, (long)_time.TotalSeconds, Average(sample => sample.Cpu), Average(sample => sample.Gpu), _samples.Max(sample => sample.Memory)));
    }

    private double? Average(Func<GameSample, double?> value) => _samples.Average(value) is { } number ? Math.Round(number, 1) : null;
}
