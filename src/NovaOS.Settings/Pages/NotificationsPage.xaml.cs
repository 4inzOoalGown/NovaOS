using System.ComponentModel;
using System.Windows;
using NovaOS.Core.Localization;
using NovaOS.Core.Notifications;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public partial class NotificationsPage
{
    private NotificationService? _service;

    public NotificationsPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _service = ((SettingsViewModel)DataContext).Shell.Notifications;
            _service.PropertyChanged += OnChanged;
            ShowButton();
        };
        Unloaded += (_, _) =>
        {
            if (_service is not null)
                _service.PropertyChanged -= OnChanged;
        };
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e) => ShowButton();

    private void ShowButton()
    {
        var text = _service!.State switch
        {
            NotificationState.NeedsAccess => "notify.ask",
            NotificationState.Denied => "common.openwindows",
            NotificationState.Unavailable => "notify.retry",
            _ => null,
        };
        Ask.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        Ask.Content = text is null ? null : Texts.Get(text);
    }

    private void OnAsk(object sender, RoutedEventArgs e)
    {
        if (_service!.State == NotificationState.Denied)
            ((SettingsViewModel)DataContext).Shell.Open("ms-settings:privacy-notifications");
        else
            _service.Apply(ask: true);
    }

    private void OnWindows(object sender, RoutedEventArgs e) => ((SettingsViewModel)DataContext).Shell.Open("ms-settings:notifications");
}
