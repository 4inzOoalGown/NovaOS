using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using NovaOS.Core.Layout;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Controls;

// Live-Bild eines fremden Fensters. Windows zeichnet es über den Inhalt des eigenen Fensters.
public sealed class WindowPreview : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(nint), typeof(WindowPreview), new PropertyMetadata((nint)0, (target, _) => ((WindowPreview)target).Attach()));

    private static readonly DependencyPropertyKey IsLiveKey = DependencyProperty.RegisterReadOnly(
        nameof(IsLive), typeof(bool), typeof(WindowPreview), new PropertyMetadata(false));

    public static readonly DependencyProperty IsLiveProperty = IsLiveKey.DependencyProperty;

    private Thumbnail? _thumbnail;
    private HwndSource? _host;
    private (PixelRect Rect, double Opacity) _shown;

    public WindowPreview()
    {
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    public nint Source { get => (nint)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

    // false = Windows liefert kein Bild
    public bool IsLive { get => (bool)GetValue(IsLiveProperty); private set => SetValue(IsLiveKey, value); }

    private void Attach()
    {
        Detach();
        if (Source == 0 || !IsLoaded || PresentationSource.FromVisual(this) is not HwndSource host)
            return;
        _thumbnail = Thumbnail.Create(host.Handle, Source);
        if (_thumbnail is null)
            return;
        _host = host;
        IsLive = true;
        CompositionTarget.Rendering += OnFrame;
        OnFrame(null, EventArgs.Empty);
    }

    private void Detach()
    {
        CompositionTarget.Rendering -= OnFrame;
        _thumbnail?.Dispose();
        _thumbnail = null;
        _host = null;
        _shown = default;
        IsLive = false;
    }

    // Folgt Layout, Bewegung und Deckkraft
    private void OnFrame(object? sender, EventArgs e)
    {
        if (_thumbnail is null || _host is not { RootVisual: { } root, CompositionTarget: { } target })
            return;
        var opacity = IsVisible && ActualWidth >= 1 && ActualHeight >= 1 && IsDescendantOf(root) ? EffectiveOpacity() : 0;
        if (opacity == 0)
        {
            if (_shown.Opacity != 0)
                _thumbnail.Hide();
            _shown = default;
            return;
        }
        var bounds = TransformToAncestor(root).TransformBounds(new Rect(RenderSize));
        var device = target.TransformToDevice;
        var area = new Rect(bounds.X * device.M11, bounds.Y * device.M22, bounds.Width * device.M11, bounds.Height * device.M22);
        var (width, height) = _thumbnail.SourceSize ?? ((int)area.Width, (int)area.Height);
        var scale = Math.Min(1, Math.Min(area.Width / width, area.Height / height));
        var left = area.X + (area.Width - width * scale) / 2;
        var top = area.Y + (area.Height - height * scale) / 2;
        var rect = new PixelRect((int)Math.Round(left), (int)Math.Round(top), (int)Math.Round(left + width * scale), (int)Math.Round(top + height * scale));
        if (_shown == (rect, opacity))
            return;
        if (_thumbnail.Show(rect, opacity))
            _shown = (rect, opacity);
        else
            Detach();
    }

    private double EffectiveOpacity()
    {
        var opacity = 1.0;
        for (DependencyObject? node = this; node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is UIElement element)
                opacity *= element.Opacity;
        return Math.Round(opacity, 2);
    }
}
