namespace NovaOS.Core.Time;

public readonly record struct CalendarDay(DateOnly Date, bool InMonth, bool IsToday);

// Sechs Wochen für die Kalenderansicht
public static class MonthGrid
{
    public static CalendarDay[] Build(int year, int month, DayOfWeek firstDay, DateOnly today)
    {
        var first = new DateOnly(year, month, 1);
        var offset = ((int)first.DayOfWeek - (int)firstDay + 7) % 7;
        return Enumerable.Range(0, 42)
            .Select(index => first.AddDays(index - offset))
            .Select(date => new CalendarDay(date, date.Month == month, date == today))
            .ToArray();
    }
}
