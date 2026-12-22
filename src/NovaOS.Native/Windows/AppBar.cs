using System.Runtime.InteropServices;
using NovaOS.Core.Layout;
using NovaOS.Core.Settings;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Reservierter Platz am Bildschirmrand
public sealed class AppBar(nint window) : IDisposable
{
    private const uint New = 0, Remove = 1, QueryPos = 2, SetPos = 3, Activate = 6, PosChanged = 9;
    public const int PositionChanged = 1, FullscreenApp = 2;

    public static readonly int Message = (int)User32.RegisterWindowMessage("NovaOS.AppBar");
    public static readonly int TaskbarCreated = (int)User32.RegisterWindowMessage("TaskbarCreated");

    private (DockEdge, PixelRect)? _last;

    public static event Action<nint, bool>? Tracked;

    public bool IsRegistered { get; private set; }

    // Verwaisten Randplatz freigeben
    public static void Release(nint window)
    {
        if (window != 0 && !User32.IsWindow(window))
            Send(window, Remove);
    }

    // Liefert den tatsächlich zugeteilten Streifen
    public PixelRect Reserve(DockEdge edge, PixelRect strip)
    {
        var data = Create(window);
        if (!IsRegistered)
        {
            data.Callback = (uint)Message;
            IsRegistered = Shell32.SHAppBarMessage(New, ref data) != 0;
            if (!IsRegistered)
                return strip;
            _last = null;
            Tracked?.Invoke(window, true);
        }

        data.Edge = edge switch { DockEdge.Left => 0, DockEdge.Top => 1, DockEdge.Right => 2, _ => 3u };
        data.Rect = new Rect(strip);
        Shell32.SHAppBarMessage(QueryPos, ref data);
        switch (edge)
        {
            case DockEdge.Left: data.Rect.Right = data.Rect.Left + strip.Width; break;
            case DockEdge.Top: data.Rect.Bottom = data.Rect.Top + strip.Height; break;
            case DockEdge.Right: data.Rect.Left = data.Rect.Right - strip.Width; break;
            default: data.Rect.Top = data.Rect.Bottom - strip.Height; break;
        }
        // Nur Änderungen melden
        if (_last != (edge, data.Rect.ToPixelRect()))
            Shell32.SHAppBarMessage(SetPos, ref data);
        _last = (edge, data.Rect.ToPixelRect());
        return data.Rect.ToPixelRect();
    }

    public void NotifyActivated() => SendOwn(Activate);

    public void NotifyMoved() => SendOwn(PosChanged);

    // Nach Neustart des Explorers
    public void Forget() => IsRegistered = false;

    public void Dispose()
    {
        if (!IsRegistered)
            return;
        Send(window, Remove);
        IsRegistered = false;
        Tracked?.Invoke(window, false);
    }

    private void SendOwn(uint message)
    {
        if (IsRegistered)
            Send(window, message);
    }

    private static void Send(nint window, uint message)
    {
        var data = Create(window);
        Shell32.SHAppBarMessage(message, ref data);
    }

    private static AppBarData Create(nint window) => new() { Size = Marshal.SizeOf<AppBarData>(), Window = window };
}
