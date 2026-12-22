using System.Windows;
using NovaOS.Core.Localization;

namespace NovaOS.UI.Controls;

public partial class NovaDialog
{
    private NovaDialog() => InitializeComponent();

    public static bool Confirm(string title, string message, string accept)
    {
        var dialog = new NovaDialog();
        dialog.Heading.Text = title;
        dialog.Message.Text = message;
        dialog.AcceptButton.Content = accept;
        return dialog.ShowDialog() == true;
    }

    public static void Inform(string title, string message)
    {
        var dialog = new NovaDialog { CancelButton = { Visibility = Visibility.Collapsed } };
        dialog.Heading.Text = title;
        dialog.Message.Text = message;
        dialog.AcceptButton.Content = Texts.Get("common.ok");
        dialog.ShowDialog();
    }

    // null = abgebrochen
    public static string? Ask(string title, string message, string accept, string initial = "", int length = 40)
    {
        var dialog = new NovaDialog { Input = { Visibility = Visibility.Visible, MaxLength = length, Text = initial } };
        dialog.Heading.Text = title;
        dialog.Message.Text = message;
        dialog.AcceptButton.Content = accept;
        System.Windows.Automation.AutomationProperties.SetName(dialog.Input, message);
        dialog.Loaded += (_, _) =>
        {
            dialog.Input.Focus();
            dialog.Input.SelectAll();
        };
        return dialog.ShowDialog() == true ? dialog.Input.Text : null;
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;
}
