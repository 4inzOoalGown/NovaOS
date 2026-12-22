using System.Windows;
using System.Windows.Controls;
using NovaOS.UI.Controls;

namespace NovaOS.UI.Services;

// Kontextmenüs mit Symbolen aufbauen
public static class Menus
{
    public static MenuItem Add(this ContextMenu menu, string? icon, string text, Action action, bool enabled = true, string? gesture = null)
    {
        var item = new MenuItem
        {
            Header = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis },
            Icon = icon is null ? null : new NovaIcon { Kind = icon, Size = 16 },
            IsEnabled = enabled,
            InputGestureText = gesture ?? "",
        };
        System.Windows.Automation.AutomationProperties.SetName(item, text);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }

    public static void AddSeparator(this ContextMenu menu)
    {
        if (menu.Items.Count > 0 && menu.Items[^1] is not Separator)
            menu.Items.Add(new Separator());
    }
}
