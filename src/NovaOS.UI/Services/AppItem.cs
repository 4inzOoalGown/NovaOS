using System.Windows.Media;
using NovaOS.Core.Apps;
using NovaOS.Core.Mvvm;

namespace NovaOS.UI.Services;

// Anwendung mit Symbol
public sealed class AppItem(AppEntry app, AppService apps, int pixels = 64) : ObservableObject
{
    private ImageSource? _icon;
    private bool _requested;

    public AppEntry App { get; } = app;
    public string Name => App.Name;
    public string Group { get; } = char.IsLetter(FirstLetter(app)) ? char.ToUpper(FirstLetter(app)).ToString() : "#";

    public ImageSource? Icon
    {
        get
        {
            if (!_requested)
                Load();
            return _icon;
        }
    }

    private async void Load()
    {
        _requested = true;
        try
        {
            _icon = await apps.IconAsync(App, pixels);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Raise(nameof(Icon));
    }

    private static char FirstLetter(AppEntry app) => Core.Search.TextMatch.Normalize(app.Name) is { Length: > 0 } name ? name[0] : '#';
}
