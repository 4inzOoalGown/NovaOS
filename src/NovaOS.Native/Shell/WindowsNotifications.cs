using NovaOS.Core.Diagnostics;
using NovaOS.Core.Notifications;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace NovaOS.Native.Shell;

// Benachrichtigungen anderer Programme über die offizielle Abhörschnittstelle von Windows.
// Windows gibt sie nur mit Zustimmung des Benutzers heraus und manchen Programmen gar nicht.
public sealed class WindowsNotifications : INotificationSource
{
    private bool _logged;

    public NotificationAccess Access
    {
        get
        {
            try
            {
                return Map(UserNotificationListener.Current.GetAccessStatus());
            }
            catch (Exception)
            {
                return NotificationAccess.Unavailable;
            }
        }
    }

    public async Task<NotificationAccess> RequestAsync()
    {
        try
        {
            return Map(await UserNotificationListener.Current.RequestAccessAsync());
        }
        catch (Exception error)
        {
            Report("Zugriff auf Benachrichtigungen nicht anfragbar", error);
            return NotificationAccess.Unavailable;
        }
    }

    public async Task<IReadOnlyList<AppNotification>?> ReadAsync()
    {
        try
        {
            var result = new List<AppNotification>();
            foreach (var notification in await UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast))
                if (Read(notification) is { } item)
                    result.Add(item);
            return result;
        }
        catch (Exception error)
        {
            Report("Benachrichtigungen nicht lesbar", error);
            return null;
        }
    }

    public bool Remove(uint id) => Try(() => UserNotificationListener.Current.RemoveNotification(id));

    public bool Clear() => Try(() => UserNotificationListener.Current.ClearNotifications());

    // Eine fehlerhafte Benachrichtigung verdirbt nicht die ganze Liste
    private static AppNotification? Read(UserNotification notification)
    {
        try
        {
            var texts = notification.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
                .Select(text => text.Text).Where(text => !string.IsNullOrWhiteSpace(text)).ToList() ?? [];
            var (app, id) = AppOf(notification);
            return new AppNotification(notification.Id, app, id, texts.FirstOrDefault() ?? "", string.Join("\n", texts.Skip(1)), notification.CreationTime);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static (string Name, string? Id) AppOf(UserNotification notification)
    {
        try
        {
            return (notification.AppInfo.DisplayInfo.DisplayName, notification.AppInfo.AppUserModelId);
        }
        catch (Exception)
        {
            return ("", null);
        }
    }

    private static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void Report(string message, Exception error)
    {
        if (!_logged)
            Log.Error(message, error);
        _logged = true;
    }

    private static NotificationAccess Map(UserNotificationListenerAccessStatus status) => status switch
    {
        UserNotificationListenerAccessStatus.Allowed => NotificationAccess.Allowed,
        UserNotificationListenerAccessStatus.Denied => NotificationAccess.Denied,
        _ => NotificationAccess.Unknown,
    };
}
