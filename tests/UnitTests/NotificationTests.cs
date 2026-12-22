using NovaOS.Core.Notifications;

namespace NovaOS.UnitTests;

public sealed class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.FromHours(1));

    private sealed class Source : INotificationSource
    {
        public List<AppNotification>? Items = [];
        public NotificationAccess Answer = NotificationAccess.Allowed;
        public int Requests;

        public NotificationAccess Access { get; set; } = NotificationAccess.Unknown;

        public Task<NotificationAccess> RequestAsync()
        {
            Requests++;
            return Task.FromResult(Access = Answer);
        }

        public Task<IReadOnlyList<AppNotification>?> ReadAsync() => Task.FromResult<IReadOnlyList<AppNotification>?>(Items?.ToList());

        public bool Remove(uint id) => Items!.RemoveAll(item => item.Id == id) > 0;

        public bool Clear()
        {
            Items!.Clear();
            return true;
        }
    }

    private static AppNotification Note(uint id, string app, int minutesAgo, string title = "Titel") =>
        new(id, app, app.ToLowerInvariant(), title, "Text", Now.AddMinutes(-minutesAgo));

    [Fact]
    public async Task Nothing_is_read_before_the_user_allows_it()
    {
        var source = new Source { Items = [Note(1, "Mail", 5)] };
        var center = new NotificationCenter(source);
        Assert.Equal(NotificationState.Off, center.State);

        await center.EnableAsync(ask: false);
        Assert.Equal(NotificationState.NeedsAccess, center.State);
        Assert.Equal(0, source.Requests);
        Assert.Empty(center.Items);

        await center.EnableAsync(ask: true);
        Assert.Equal(NotificationState.Ready, center.State);
        Assert.Equal(1, source.Requests);
        Assert.Single(center.Items);
    }

    [Theory]
    [InlineData(NotificationAccess.Denied, NotificationState.Denied)]
    [InlineData(NotificationAccess.Unavailable, NotificationState.Unavailable)]
    [InlineData(NotificationAccess.Unknown, NotificationState.NeedsAccess)]
    public async Task Refusal_is_shown_as_it_is(NotificationAccess answer, NotificationState state)
    {
        var source = new Source { Answer = answer, Items = [Note(1, "Mail", 5)] };
        var center = new NotificationCenter(source);
        await center.EnableAsync(ask: true);
        Assert.Equal(state, center.State);
        Assert.Empty(center.Items);
        Assert.Equal(0, center.Unread);
    }

    [Fact]
    public async Task Newest_come_first_and_apps_are_grouped()
    {
        var source = new Source { Access = NotificationAccess.Allowed, Items = [Note(1, "Mail", 30), Note(2, "Chat", 2), Note(3, "Mail", 10), Note(4, "Chat", 50)] };
        var center = new NotificationCenter(source);
        await center.EnableAsync(ask: false);
        Assert.Equal([2u, 3u, 1u, 4u], center.Items.Select(item => item.Id));
        Assert.Equal(["Chat", "Mail"], center.Groups.Select(group => group.App));
        Assert.Equal([2u, 4u], center.Groups[0].Items.Select(item => item.Id));
        Assert.Equal(0, source.Requests);
    }

    [Fact]
    public async Task Unread_counts_only_what_was_not_seen()
    {
        var source = new Source { Access = NotificationAccess.Allowed, Items = [Note(1, "Mail", 30), Note(2, "Chat", 2)] };
        var center = new NotificationCenter(source);
        var changes = 0;
        center.Changed += () => changes++;
        await center.EnableAsync(ask: false);
        Assert.Equal(2, center.Unread);

        center.MarkSeen();
        Assert.Equal(0, center.Unread);
        source.Items!.Add(Note(3, "Mail", 0));
        await center.RefreshAsync();
        Assert.Equal(1, center.Unread);

        var before = changes;
        await center.RefreshAsync();
        Assert.Equal(before, changes);

        source.Items.RemoveAll(item => item.Id == 3);
        await center.RefreshAsync();
        Assert.Equal(0, center.Unread);
        source.Items.Add(Note(3, "Mail", 0));
        await center.RefreshAsync();
        Assert.Equal(1, center.Unread);
    }

    [Fact]
    public async Task Removing_and_clearing_go_through_windows()
    {
        var source = new Source { Access = NotificationAccess.Allowed, Items = [Note(1, "Mail", 30), Note(2, "Chat", 2), Note(3, "Chat", 3)] };
        var center = new NotificationCenter(source);
        await center.EnableAsync(ask: false);
        center.Remove(2);
        Assert.Equal([3u, 1u], center.Items.Select(item => item.Id));
        Assert.Equal(2, source.Items!.Count);
        center.Remove(77);
        Assert.Equal(2, center.Items.Count);
        center.Clear();
        Assert.Empty(center.Items);
        Assert.Empty(source.Items);
    }

    [Fact]
    public async Task Failure_while_reading_is_not_hidden()
    {
        var source = new Source { Access = NotificationAccess.Allowed, Items = [Note(1, "Mail", 30)] };
        var center = new NotificationCenter(source);
        await center.EnableAsync(ask: false);
        source.Items = null;
        await center.RefreshAsync();
        Assert.Equal(NotificationState.Unavailable, center.State);
        Assert.Empty(center.Items);

        source.Access = NotificationAccess.Denied;
        source.Items = [];
        await center.EnableAsync(ask: false);
        Assert.Equal(NotificationState.Denied, center.State);
    }

    [Fact]
    public async Task Turning_off_forgets_everything()
    {
        var source = new Source { Access = NotificationAccess.Allowed, Items = [Note(1, "Mail", 30)] };
        var center = new NotificationCenter(source);
        await center.EnableAsync(ask: false);
        center.MarkSeen();
        center.Disable();
        Assert.Equal(NotificationState.Off, center.State);
        Assert.Empty(center.Items);
        await center.RefreshAsync();
        Assert.Empty(center.Items);
        await center.EnableAsync(ask: false);
        Assert.Equal(1, center.Unread);
    }

    [Theory]
    [InlineData(0, "age.now", null)]
    [InlineData(1, "age.minutes", 1)]
    [InlineData(59, "age.minutes", 59)]
    [InlineData(60, "age.hours", 1)]
    [InlineData(1439, "age.hours", 23)]
    public void Age_is_given_in_plain_words(int minutes, string key, int? value) =>
        Assert.Equal((key, (object?)value), NotificationAge.Of(Now.AddMinutes(-minutes), Now));

    [Fact]
    public void Old_notifications_show_their_date()
    {
        var (key, value) = NotificationAge.Of(Now.AddDays(-3), Now);
        Assert.Equal("age.date", key);
        Assert.IsType<DateTime>(value);
    }
}
