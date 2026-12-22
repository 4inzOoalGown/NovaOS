using System.Windows.Media;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Windowing;
using NovaOS.UI.Services;

namespace NovaOS.Overview;

// Karte eines Fensters in der Übersicht
public sealed class OverviewItem(WindowInfo window) : ObservableObject
{
    private WindowInfo _window = window;
    private double _left, _top, _width, _height;
    private bool _isSelected;

    public WindowInfo Window => _window;
    public nint Handle => _window.Handle;
    public ImageSource? Icon { get; } = AppService.WindowIcon(window.Handle);
    public string Title => _window.Title;
    public bool IsMinimized => _window.IsMinimized;
    public nint Source => _window.IsMinimized ? 0 : _window.Handle;

    public double Left { get => _left; private set => Set(ref _left, value); }
    public double Top { get => _top; private set => Set(ref _top, value); }
    public double Width { get => _width; private set => Set(ref _width, value); }
    public double Height { get => _height; private set => Set(ref _height, value); }
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    public void Update(WindowInfo window)
    {
        var (title, minimized) = (Title, IsMinimized);
        _window = window;
        if (title != Title)
            Raise(nameof(Title));
        if (minimized == IsMinimized)
            return;
        Raise(nameof(IsMinimized));
        Raise(nameof(Source));
    }

    public void Place(Core.Layout.PixelRect card) => (Left, Top, Width, Height) = (card.Left, card.Top, card.Width, card.Height);
}
