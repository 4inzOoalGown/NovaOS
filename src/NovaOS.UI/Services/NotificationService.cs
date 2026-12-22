using System.Windows.Threading;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Notifications;
using NovaOS.Core.Settings;

namespace NovaOS.UI.Services;

// Benachrichtigungen für Dock und Einstellungen, nur solange eingeschaltet
public sealed class NotificationService : ObservableObject, IDisposable
{
    private readonly SettingsStore _settings;
    private readonly DispatcherTimer _timer;
    private bool _busy, _paused;

    public NotificationService(SettingsStore settings, INotificationSource source, Dispatcher dispatcher)
    {
        _settings = settings;
        Center = new NotificationCenter(source);
        Center.Changed += () => Raise("");
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += (_, _) => Refresh();
        settings.Changed += OnSettingsChanged;
        Texts.Changed += OnTextsChanged;
        Apply(ask: false);
    }

    public NotificationCenter Center { get; }
    public bool IsEnabled => _settings.Current.Notifications.Enabled;
    public bool ShowContent => _settings.Current.Notifications.ShowContent;
    public NotificationState State => Center.State;
    public int Unread => Center.Unread;
    public bool HasUnread => Unread > 0;
    public string UnreadText => Unread > 9 ? "9+" : Unread.ToString(Texts.Culture);
    public string Tip => State == NotificationState.Ready
        ? Unread == 0 ? Texts.Get("notify.none") : Texts.Format("notify.unread", Unread)
        : StateText;

    public string StateText => Texts.Get(State switch
    {
        NotificationState.Ready => "notify.state.ready",
        NotificationState.NeedsAccess => "notify.state.needsaccess",
        NotificationState.Denied => "notify.state.denied",
        NotificationState.Unavailable => "notify.state.unavailable",
        _ => "notify.state.off",
    });

    // ask = Windows darf um Erlaubnis fragen
    public async void Apply(bool ask)
    {
        if (IsEnabled)
            await Center.EnableAsync(ask);
        else
            Center.Disable();
        UpdateTimer();
    }

    public async void Refresh()
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            await Center.RefreshAsync();
        }
        finally
        {
            _busy = false;
        }
        UpdateTimer();
    }

    // Während eines Vollbildprogramms ruht die Abfrage
    public void Pause(bool paused)
    {
        _paused = paused;
        UpdateTimer();
    }

    public void Dispose()
    {
        _timer.Stop();
        _settings.Changed -= OnSettingsChanged;
        Texts.Changed -= OnTextsChanged;
    }

    private void UpdateTimer() => _timer.IsEnabled = !_paused && State == NotificationState.Ready;

    private void OnTextsChanged() => Raise("");

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null || property == nameof(NotificationSettings.Enabled))
            Apply(ask: section is not null);
        else if (section is NotificationSettings)
            Raise("");
    }
}
