using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using NovaOS.Core.Localization;
using NovaOS.Core.Notifications;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

public sealed record NoteView(uint Id, string? AppId, string Title, string Text, string Age);

public sealed record NoteGroupView(string App, IReadOnlyList<NoteView> Items);

// Benachrichtigungen anderer Programme, nach Programm geordnet
public partial class NotificationFlyout
{
    private readonly INovaShell _shell;
    private readonly NotificationService _service;

    public NotificationFlyout(INovaShell shell)
    {
        _shell = shell;
        _service = shell.Notifications;
        InitializeComponent();
        Render();
        _service.PropertyChanged += OnChanged;
        Closed += (_, _) => _service.PropertyChanged -= OnChanged;
        _service.Refresh();
        Loaded += (_, _) => _service.Center.MarkSeen();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e) => Render();

    private void Render()
    {
        var center = _service.Center;
        var now = DateTimeOffset.Now;
        Groups.ItemsSource = center.Groups.Select(group => new NoteGroupView(
            group.App.Length > 0 ? group.App : Texts.Get("notify.unknownapp"),
            group.Items.Select(item => View(item, now)).ToList())).ToList();
        ClearButton.Visibility = center.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var (text, button) = center.State switch
        {
            NotificationState.Ready when center.Items.Count == 0 => ("notify.empty", null),
            NotificationState.Ready => (null, null),
            NotificationState.NeedsAccess => ("notify.needsaccess", "notify.ask"),
            NotificationState.Denied => ("notify.denied", "common.openwindows"),
            NotificationState.Unavailable => ("notify.unavailable", "notify.retry"),
            _ => ("notify.off", (string?)"notify.enable"),
        };
        Message.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        MessageText.Text = text is null ? "" : Texts.Get(text);
        MessageButton.Visibility = button is null ? Visibility.Collapsed : Visibility.Visible;
        MessageButton.Content = button is null ? null : Texts.Get(button);
    }

    private NoteView View(AppNotification item, DateTimeOffset now)
    {
        var (key, value) = NotificationAge.Of(item.Time, now);
        var open = _service.ShowContent;
        var title = open && item.Title.Length > 0 ? item.Title : Texts.Get("notify.hidden");
        return new NoteView(item.Id, item.AppId, title, open ? item.Text : "", Texts.Format(key, value));
    }

    private void OnMessageButton(object sender, RoutedEventArgs e)
    {
        switch (_service.State)
        {
            case NotificationState.Denied:
                Leave(() => _shell.Open("ms-settings:privacy-notifications"));
                break;
            case NotificationState.Off:
                _shell.Settings.Current.Notifications.Enabled = true;
                break;
            default:
                _service.Apply(ask: true);
                break;
        }
    }

    // Öffnet das Programm, von dem die Benachrichtigung stammt
    private void OnOpen(object sender, MouseButtonEventArgs e)
    {
        var note = (NoteView)((FrameworkElement)sender).DataContext;
        if (note.AppId is not null && _shell.Apps.Catalog.Find(note.AppId) is { } app)
            Leave(() => _shell.Apps.Launch(app));
    }

    private void OnRemove(object sender, RoutedEventArgs e) => _service.Center.Remove(((NoteView)((FrameworkElement)sender).DataContext).Id);

    private void OnClear(object sender, RoutedEventArgs e) => _service.Center.Clear();

    private void OnWindows(object sender, RoutedEventArgs e) => Leave(() => _shell.Open("ms-settings:notifications"));

    private void OnSettings(object sender, RoutedEventArgs e) => Leave(() => _shell.OpenSettings("notifications"));

    private void Leave(Action action)
    {
        CloseOnce();
        Dispatcher.BeginInvoke(DispatcherPriority.Background, action);
    }
}
