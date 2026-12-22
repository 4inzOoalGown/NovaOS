using System.Windows;
using NovaOS.Core.Localization;

namespace NovaOS.UI.Controls;

// Fragt nach dem Passwort, bis es stimmt oder abgebrochen wird
public partial class PasswordDialog
{
    private const int LongestPause = 10;
    private readonly Func<string, bool> _matches;
    private int _wrong;

    public PasswordDialog(Func<string, bool> matches)
    {
        InitializeComponent();
        _matches = matches;
        Heading.Text = Texts.Get("access.title");
        Message.Text = Texts.Get("access.info");
        AcceptButton.Content = Texts.Get("access.start");
        Loaded += (_, _) =>
        {
            Activate();
            Input.Focus();
        };
    }

    private async void OnAccept(object sender, RoutedEventArgs e)
    {
        AcceptButton.IsEnabled = Input.IsEnabled = false;
        Problem.Text = "";
        var entered = Input.Password;
        if (await Task.Run(() => _matches(entered)))
        {
            if (IsVisible)
                DialogResult = true;
            return;
        }
        Problem.Text = Texts.Get("access.wrong");
        Input.Clear();
        await Task.Delay(TimeSpan.FromSeconds(Math.Min(++_wrong, LongestPause)));
        AcceptButton.IsEnabled = Input.IsEnabled = true;
        Input.Focus();
    }
}
