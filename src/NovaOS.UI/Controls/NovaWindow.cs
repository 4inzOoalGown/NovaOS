using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using NovaOS.Native.Windows;
using NovaOS.UI.Theming;

namespace NovaOS.UI.Controls;

// Normales Programmfenster mit eigener Titelleiste
public class NovaWindow : Window
{
    private readonly bool _backdrop = Backdrop.IsSupported;

    static NovaWindow() => DefaultStyleKeyProperty.OverrideMetadata(typeof(NovaWindow), new FrameworkPropertyMetadata(typeof(NovaWindow)));

    public NovaWindow()
    {
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 40,
            CornerRadius = default,
            GlassFrameThickness = _backdrop ? new Thickness(-1) : new Thickness(0),
            ResizeBorderThickness = new Thickness(6),
            UseAeroCaptionButtons = false,
        });
        CommandBindings.Add(new(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));
        CommandBindings.Add(new(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new(SystemCommands.MaximizeWindowCommand, (_, _) =>
        {
            if (WindowState == WindowState.Maximized)
                SystemCommands.RestoreWindow(this);
            else
                SystemCommands.MaximizeWindow(this);
        }));
        ThemeManager.Changed += OnThemeChanged;
        Closed += (_, _) => ThemeManager.Changed -= OnThemeChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OnThemeChanged();
    }

    private void OnThemeChanged()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == 0)
            return;
        var glass = Backdrop.Apply(handle, BackdropKind.Mica, ThemeManager.Current.IsDark) && _backdrop;
        if (glass)
        {
            HwndSource.FromHwnd(handle)!.CompositionTarget!.BackgroundColor = Colors.Transparent;
            Background = ThemeManager.ToBrush(ThemeManager.Current.Background.WithAlpha(0.72));
        }
        else
        {
            SetResourceReference(BackgroundProperty, "Nova.Background");
        }
    }
}
