using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using NovaOS.Core.Layout;
using NovaOS.Native.Windows;
using NovaOS.UI.Theming;

namespace NovaOS.UI.Controls;

// Rahmenloses Fenster für Dock, Startmenü und Einblendungen
public class GlassWindow : Window
{
    public static readonly DependencyProperty GlassRadiusProperty = DependencyProperty.Register(
        nameof(GlassRadius), typeof(CornerRadius), typeof(GlassWindow));

    private readonly bool _backdrop = Backdrop.IsSupported;

    public GlassWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        // Ohne Glaseffekt bleibt ein Fenster mit Fensterbildern undurchsichtig und eckig
        var solid = !_backdrop && ShowsOtherWindows;
        AllowsTransparency = !_backdrop && !solid;
        if (solid)
            SetResourceReference(BackgroundProperty, "Nova.Surface");
        else
            Background = Brushes.Transparent;
        // Windows 11 rundet Fenster immer mit 8 Einheiten
        GlassRadius = new CornerRadius(_backdrop ? 8 : solid ? 0 : 14);
        SetResourceReference(StyleProperty, "Nova.Window");
        ThemeManager.Changed += OnThemeChanged;
        Closed += (_, _) => ThemeManager.Changed -= OnThemeChanged;
    }

    public CornerRadius GlassRadius { get => (CornerRadius)GetValue(GlassRadiusProperty); set => SetValue(GlassRadiusProperty, value); }

    public nint Handle { get; private set; }

    protected virtual bool CanActivate => true;

    // Windows zeichnet Fensterbilder nicht zuverlässig in durchscheinende Fenster
    protected virtual bool ShowsOtherWindows => false;

    public void MoveTo(PixelRect rect)
    {
        if (Handle != 0)
            WindowPlacement.Move(Handle, rect);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(Handle)!;
        source.AddHook(OnMessage);
        if (_backdrop)
            source.CompositionTarget!.BackgroundColor = Colors.Transparent;
        WindowPlacement.HideFromSwitcher(Handle, CanActivate);
        OnThemeChanged();
    }

    protected virtual nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        switch (message)
        {
            case WindowPlacement.MouseActivate when !CanActivate:
                handled = true;
                return WindowPlacement.DoNotActivate;
            case WindowPlacement.NcActivate when _backdrop && wParam == 0:
                Backdrop.KeepActiveLook(window);
                handled = true;
                return 1;
        }
        return 0;
    }

    private void OnThemeChanged()
    {
        if (Handle == 0)
            return;
        Backdrop.Apply(Handle, BackdropKind.Acrylic, ThemeManager.Current.IsDark);
        Backdrop.KeepActiveLook(Handle);
    }
}
