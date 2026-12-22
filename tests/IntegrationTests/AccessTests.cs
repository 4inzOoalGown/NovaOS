using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using NovaOS.UI.Controls;

namespace NovaOS.IntegrationTests;

public sealed class AccessTests
{
    [Fact]
    public Task Dialog_opens_only_with_the_right_password() => WpfHost.Run(async () =>
    {
        var dialog = new PasswordDialog(entered => entered == "richtig");
        var result = new TaskCompletionSource<bool?>();
        _ = Dispatcher.CurrentDispatcher.BeginInvoke(() => result.SetResult(dialog.ShowDialog()));
        Assert.True(await WpfHost.Until(() => dialog.IsVisible));
        dialog.Input.Password = "falsch";
        dialog.AcceptButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(await WpfHost.Until(() => dialog.Problem.Text.Length > 0));
        Assert.True(dialog.IsVisible);
        Assert.False(dialog.AcceptButton.IsEnabled);
        Assert.Equal("", dialog.Input.Password);
        Assert.True(await WpfHost.Until(() => dialog.AcceptButton.IsEnabled));
        dialog.Input.Password = "richtig";
        dialog.AcceptButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(await result.Task);
    });
}
