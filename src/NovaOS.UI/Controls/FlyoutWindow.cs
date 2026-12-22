using System.Windows;
using System.Windows.Input;
using NovaOS.Core.Layout;
using NovaOS.Core.Settings;
using NovaOS.Native.Windows;
using NovaOS.UI.Theming;

namespace NovaOS.UI.Controls;

// Einblendung neben dem Dock, schließt beim Verlassen
public class FlyoutWindow : GlassWindow
{
    private Func<PixelRect, PixelRect>? _place;
    private bool _closing;

    public FlyoutWindow()
    {
        SizeToContent = SizeToContent.WidthAndHeight;
        Topmost = true;
        ShowActivated = CanActivate;
        Left = Top = -20000;
        SizeChanged += (_, _) => Place();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                CloseOnce();
        };
        Deactivated += (_, _) => CloseOnce();
        Closing += (_, _) => _closing = true;
    }

    public void ShowAt(PixelRect dock, MonitorInfo monitor, DockEdge edge, int anchor)
    {
        _place = size => DockLayout.Flyout(dock, monitor.Bounds, edge, anchor, size.Width, size.Height, monitor.Scale);
        Left = monitor.Bounds.Left / monitor.Scale;
        Top = -20000;
        Show();
        Place();
        if (CanActivate)
        {
            Activate();
            WindowActions.Activate(Handle);
        }
        if (Content is FrameworkElement content)
            Motion.Enter(content, y: edge == DockEdge.Top ? -10 : edge == DockEdge.Bottom ? 10 : 0);
    }

    public void CloseOnce()
    {
        if (!_closing)
            Close();
    }

    private void Place()
    {
        if (_place is not null && Handle != 0)
            MoveTo(_place(WindowPlacement.Bounds(Handle)));
    }
}
