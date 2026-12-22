using System.Windows.Controls;
using NovaOS.Core.Localization;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Services;

// Menüeinträge für ein einzelnes fremdes Fenster
public static class WindowMenu
{
    private static readonly SnapZone[][] Zones =
    [
        [SnapZone.Left, SnapZone.Right, SnapZone.Top, SnapZone.Bottom],
        [SnapZone.TopLeft, SnapZone.TopRight, SnapZone.BottomLeft, SnapZone.BottomRight],
        [SnapZone.LeftThird, SnapZone.MiddleThird, SnapZone.RightThird, SnapZone.LeftTwoThirds, SnapZone.RightTwoThirds],
        [SnapZone.Center, SnapZone.Maximize],
    ];

    public static string IconOf(SnapZone zone) => $"snap-{zone.ToString().ToLowerInvariant()}";

    public static string TextOf(SnapZone zone) => Texts.Get($"snap.{zone.ToString().ToLowerInvariant()}");

    public static void Fill(ItemsControl menu, WindowInfo window, WindowService windows, Action? before = null)
    {
        var snapMenu = menu.AddSubmenu("snap-left", Texts.Get("window.arrange"));
        foreach (var group in Zones)
        {
            snapMenu.AddSeparator();
            foreach (var zone in group.Where(zone => zone != SnapZone.Maximize || window.CanResize))
                snapMenu.Add(IconOf(zone), TextOf(zone), () => Run(() => windows.Snap(window.Handle, zone)));
        }
        var monitors = Monitors.All();
        for (var index = 0; index < monitors.Count && monitors.Count > 1; index++)
        {
            var target = monitors[index];
            if (target.Id != window.MonitorId)
                menu.Add("monitor-move", Texts.Format("window.moveto", index + 1), () => Run(() => windows.MoveTo(window.Handle, target)));
        }
        menu.AddSeparator();
        if (window.IsMinimized)
            menu.Add("restore", Texts.Get("window.restore"), () => Run(() => WindowActions.Activate(window.Handle)));
        else
            menu.Add("minimize", Texts.Get("window.minimize"), () => Run(() => WindowActions.MinimizeWindow(window.Handle)));
        menu.Add("close", Texts.Get("window.close"), () => WindowActions.Close(window.Handle));

        void Run(Action action)
        {
            before?.Invoke();
            action();
        }
    }
}
