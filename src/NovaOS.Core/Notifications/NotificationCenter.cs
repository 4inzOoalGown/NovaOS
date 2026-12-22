namespace NovaOS.Core.Notifications;

public enum NotificationAccess { Unknown, Allowed, Denied, Unavailable }

public enum NotificationState { Off, NeedsAccess, Denied, Unavailable, Ready }

public sealed record AppNotification(uint Id, string App, string? AppId, string Title, string Text, DateTimeOffset Time);

public sealed record NotificationGroup(string App, string? AppId, IReadOnlyList<AppNotification> Items);

// Quelle der Benachrichtigungen, in Windows die offizielle Abhörschnittstelle
public interface INotificationSource
{
    // Stand, ohne den Benutzer zu fragen
    NotificationAccess Access { get; }

    // Kann eine Rückfrage von Windows auslösen
    Task<NotificationAccess> RequestAsync();

    // null = Windows liefert nichts
    Task<IReadOnlyList<AppNotification>?> ReadAsync();

    bool Remove(uint id);
    bool Clear();
}

// Liste der Benachrichtigungen samt Zustand, ohne eigene Speicherung
public sealed class NotificationCenter(INotificationSource source)
{
    private readonly HashSet<uint> _seen = [];

    public NotificationState State { get; private set; } = NotificationState.Off;

    // Neueste zuerst
    public IReadOnlyList<AppNotification> Items { get; private set; } = [];

    public int Unread => Items.Count(item => !_seen.Contains(item.Id));

    public IReadOnlyList<NotificationGroup> Groups => Items
        .GroupBy(item => item.AppId ?? item.App, StringComparer.OrdinalIgnoreCase)
        .Select(group => new NotificationGroup(group.First().App, group.First().AppId, group.ToList()))
        .ToList();

    public event Action? Changed;

    // ask = Windows darf den Benutzer um Erlaubnis bitten
    public async Task EnableAsync(bool ask)
    {
        var access = source.Access;
        if (access == NotificationAccess.Unknown && ask)
            access = await source.RequestAsync();
        Set(access switch
        {
            NotificationAccess.Allowed => NotificationState.Ready,
            NotificationAccess.Denied => NotificationState.Denied,
            NotificationAccess.Unavailable => NotificationState.Unavailable,
            _ => NotificationState.NeedsAccess,
        }, State == NotificationState.Ready ? Items : []);
        if (State == NotificationState.Ready)
            await RefreshAsync();
    }

    public void Disable()
    {
        _seen.Clear();
        Set(NotificationState.Off, []);
    }

    public async Task RefreshAsync()
    {
        if (State != NotificationState.Ready)
            return;
        var items = await source.ReadAsync();
        if (State != NotificationState.Ready)
            return;
        if (items is null)
        {
            Set(source.Access == NotificationAccess.Denied ? NotificationState.Denied : NotificationState.Unavailable, []);
            return;
        }
        var sorted = items.OrderByDescending(item => item.Time).ThenByDescending(item => item.Id).ToList();
        _seen.IntersectWith(sorted.Select(item => item.Id));
        if (!sorted.SequenceEqual(Items))
            Set(State, sorted);
    }

    public void MarkSeen()
    {
        var before = Unread;
        _seen.UnionWith(Items.Select(item => item.Id));
        if (before != 0)
            Changed?.Invoke();
    }

    public void Remove(uint id)
    {
        if (State == NotificationState.Ready && source.Remove(id))
            Set(State, Items.Where(item => item.Id != id).ToList());
    }

    public void Clear()
    {
        if (State == NotificationState.Ready && source.Clear())
            Set(State, []);
    }

    private void Set(NotificationState state, IReadOnlyList<AppNotification> items)
    {
        (State, Items) = (state, items);
        Changed?.Invoke();
    }
}

public static class NotificationAge
{
    // Textschlüssel und Wert für „vor 5 Min.“
    public static (string Key, object? Value) Of(DateTimeOffset time, DateTimeOffset now)
    {
        var age = now - time;
        if (age < TimeSpan.FromMinutes(1))
            return ("age.now", null);
        if (age < TimeSpan.FromHours(1))
            return ("age.minutes", (int)age.TotalMinutes);
        if (age < TimeSpan.FromHours(24))
            return ("age.hours", (int)age.TotalHours);
        return ("age.date", time.LocalDateTime);
    }
}
