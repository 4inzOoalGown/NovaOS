using NovaOS.Core.Layout;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Lebendes Abbild eines Fensters, das Windows selbst in ein eigenes Fenster zeichnet
public sealed class Thumbnail : IDisposable
{
    private const uint RectDestination = 0x1, UseOpacity = 0x4, UseVisible = 0x8, UseClientAreaOnly = 0x10;
    private nint _handle;

    private Thumbnail(nint handle) => _handle = handle;

    // null = von Windows abgelehnt
    public static Thumbnail? Create(nint destination, nint source)
    {
        try
        {
            return User32.DwmRegisterThumbnail(destination, source, out var handle) == 0 && handle != 0 ? new Thumbnail(handle) : null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    public (int Width, int Height)? SourceSize =>
        _handle != 0 && User32.DwmQueryThumbnailSourceSize(_handle, out var size) == 0 && size is { Width: > 0, Height: > 0 }
            ? (size.Width, size.Height) : null;

    // Zielfläche in Pixeln des eigenen Fensters
    public bool Show(PixelRect destination, double opacity = 1)
    {
        var properties = new ThumbnailProperties
        {
            Flags = RectDestination | UseOpacity | UseVisible | UseClientAreaOnly,
            Destination = new Rect(destination),
            Opacity = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255),
            Visible = 1,
        };
        return _handle != 0 && User32.DwmUpdateThumbnailProperties(_handle, ref properties) == 0;
    }

    public void Hide()
    {
        var properties = new ThumbnailProperties { Flags = UseVisible };
        if (_handle != 0)
            User32.DwmUpdateThumbnailProperties(_handle, ref properties);
    }

    public void Dispose()
    {
        if (_handle != 0)
            User32.DwmUnregisterThumbnail(_handle);
        _handle = 0;
    }
}
