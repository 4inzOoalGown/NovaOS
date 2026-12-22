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
    private static readonly DependencyPropertyKey ZoomKey = DependencyProperty.RegisterReadOnly(
        nameof(Zoom), typeof(Transform), typeof(NovaWindow), new PropertyMetadata(Transform.Identity));

    public static readonly DependencyProperty ZoomProperty = ZoomKey.DependencyProperty;

    private readonly bool _backdrop = Backdrop.IsSupported;
    private (double Width, double Height, double MinWidth, double MinHeight)? _size;
    private double _scale = 1;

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

    // Textgröße für den Inhalt
    public Transform Zoom { get => (Transform)GetValue(ZoomProperty); private set => SetValue(ZoomKey, value); }

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        _size = (Width, Height, MinWidth, MinHeight);
        Resize();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        OnThemeChanged();
    }

    private void Resize()
    {
        if (_size is not { } size)
            return;
        var smallest = (Width: size.MinWidth > 0 ? size.MinWidth : size.Width, Height: size.MinHeight > 0 ? size.MinHeight : size.Height);
        var scale = ThemeManager.TextScaleFor(double.IsNaN(smallest.Width) ? 1 : smallest.Width, double.IsNaN(smallest.Height) ? 1 : smallest.Height);
        if (scale == _scale)
            return;
        _scale = scale;
        Zoom = ThemeManager.Zoom(scale);
        var area = SystemParameters.WorkArea;
        (MinWidth, MinHeight) = (size.MinWidth * scale, size.MinHeight * scale);
        if (WindowState != WindowState.Normal)
            return;
        Width = Math.Min(size.Width * scale, area.Width);
        if (!double.IsNaN(size.Height))
            Height = Math.Min(size.Height * scale, area.Height);
    }

    private void OnThemeChanged()
    {
        Resize();
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == 0)
            return;
        var glass = Backdrop.Apply(handle, BackdropKind.Mica, ThemeManager.Current.IsDark) && _backdrop && !ThemeManager.Current.IsContrast;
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
