using System.Windows;
using NovaOS.Core.Localization;

namespace NovaOS.UI.Controls;

public partial class NovaDialog
{
    private NovaDialog() => InitializeComponent();

    public static bool Confirm(string title, string message, string accept, string? refuse = null)
    {
        var dialog = new NovaDialog();
        dialog.Heading.Text = title;
        dialog.Message.Text = message;
        dialog.AcceptButton.Content = accept;
        if (refuse is not null)
            dialog.CancelButton.Content = refuse;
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

    // Stimmt nach Ablauf der Zeit von selbst zu, der Text erhält die Restzeit
    public static bool ConfirmAfter(string title, string textKey, string accept, TimeSpan time)
    {
        var dialog = new NovaDialog();
        dialog.Heading.Text = title;
        dialog.AcceptButton.Content = accept;
        dialog.AcceptButton.IsDefault = false;
        var end = DateTime.UtcNow + time;
        void Show() => dialog.Message.Text = Texts.Format(textKey, (end - DateTime.UtcNow).ToString(@"m\:ss", Texts.Culture));
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            if (DateTime.UtcNow >= end)
                dialog.DialogResult = true;
            else
                Show();
        };
        dialog.Closed += (_, _) => timer.Stop();
        dialog.ContentRendered += (_, _) => timer.Start();
        Show();
        return dialog.ShowDialog() == true;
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
