using System.Windows;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

// Offene Fenster einer Anwendung
public partial class WindowListFlyout
{
    private readonly INovaShell _shell;

    public WindowListFlyout(DockItem item, INovaShell shell)
    {
        _shell = shell;
        Key = item.Key;
        InitializeComponent();
        Heading.Text = item.Name;
        List.ItemsSource = item.Windows;
        shell.Windows.Changed += Refresh;
        Closed += (_, _) => shell.Windows.Changed -= Refresh;
    }

    public string Key { get; }

    private void Refresh()
    {
        var shown = ((IEnumerable<WindowInfo>)List.ItemsSource).Select(window => window.Handle).ToHashSet();
        var windows = _shell.Windows.Windows.Where(window => shown.Contains(window.Handle)).ToList();
        if (windows.Count == 0)
            CloseOnce();
        else
            List.ItemsSource = windows;
    }

    private void OnActivate(object sender, RoutedEventArgs e)
    {
        WindowActions.Activate(HandleOf(sender));
        CloseOnce();
    }

    private void OnCloseWindow(object sender, RoutedEventArgs e) => WindowActions.Close(HandleOf(sender));

    private static nint HandleOf(object sender) => ((WindowInfo)((FrameworkElement)sender).DataContext).Handle;
}
