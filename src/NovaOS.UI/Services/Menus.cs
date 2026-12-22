using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NovaOS.Native.Windows;
using NovaOS.UI.Controls;

namespace NovaOS.UI.Services;

// Kontextmenüs mit Symbolen aufbauen
public static class Menus
{
    public static MenuItem Add(this ItemsControl menu, string? icon, string text, Action action, bool enabled = true, string? gesture = null, bool check = false)
    {
        var item = new MenuItem
        {
            Header = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis },
            Icon = icon is null ? null : new NovaIcon { Kind = icon, Size = 16 },
            IsEnabled = enabled,
            IsChecked = check,
            InputGestureText = gesture ?? "",
        };
        System.Windows.Automation.AutomationProperties.SetName(item, text);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }

    public static MenuItem AddSubmenu(this ItemsControl menu, string? icon, string text)
    {
        var item = new MenuItem
        {
            Header = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis },
            Icon = icon is null ? null : new NovaIcon { Kind = icon, Size = 16 },
        };
        System.Windows.Automation.AutomationProperties.SetName(item, text);
        menu.Items.Add(item);
        return item;
    }

    public static void AddSeparator(this ItemsControl menu)
    {
        if (menu.Items.Count > 0 && menu.Items[^1] is not Separator)
            menu.Items.Add(new Separator());
    }

    // Menüs brauchen ein aktives Fenster, danach bekommt das vorige den Fokus zurück
    public static void Open(ContextMenu menu, nint owner, Action<bool>? opened = null)
    {
        var previous = WindowActions.Foreground;
        WindowActions.Activate(owner);
        opened?.Invoke(true);
        menu.Closed += Closed;
        menu.IsOpen = true;

        void Closed(object sender, RoutedEventArgs args)
        {
            menu.Closed -= Closed;
            opened?.Invoke(false);
            menu.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (WindowActions.Foreground == owner && previous != 0)
                    WindowActions.Activate(previous);
            });
        }
    }
}
