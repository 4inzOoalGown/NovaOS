namespace NovaOS.Core.Updates;

// Geplanter Neustart, gilt solange NovaOS läuft
public sealed class RestartPlan
{
    public static readonly TimeSpan Notice = TimeSpan.FromMinutes(2), Delay = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Late = TimeSpan.FromMinutes(5);

    public DateTime? Time { get; private set; }

    public static DateTime Next(TimeOnly time, DateTime now)
    {
        var today = now.Date + time.ToTimeSpan();
        return today > now ? today : today.AddDays(1);
    }

    public void Set(DateTime? time) => Time = time;

    // true = jetzt nachfragen. Verpasste Termine, etwa im Energiesparmodus, verfallen
    public bool IsDue(DateTime now, bool isBusy)
    {
        if (Time is not { } time || now < time)
            return false;
        if (now - time > Late)
        {
            Time = null;
            return false;
        }
        if (isBusy)
        {
            Time = now + Delay;
            return false;
        }
        Time = null;
        return true;
    }
}
