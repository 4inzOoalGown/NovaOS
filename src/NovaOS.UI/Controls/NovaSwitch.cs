using System.Windows.Controls;
using System.Windows.Media;
using NovaOS.UI.Theming;

namespace NovaOS.UI.Controls;

public sealed class NovaSwitch : CheckBox
{
    private const double Distance = 18;
    private TranslateTransform? _thumb;

    static NovaSwitch() => DefaultStyleKeyProperty.OverrideMetadata(typeof(NovaSwitch), new System.Windows.FrameworkPropertyMetadata(typeof(NovaSwitch)));

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _thumb = new TranslateTransform(IsChecked == true ? Distance : 0, 0);
        if (GetTemplateChild("Thumb") is System.Windows.UIElement thumb)
            thumb.RenderTransform = _thumb;
    }

    protected override void OnChecked(System.Windows.RoutedEventArgs e)
    {
        base.OnChecked(e);
        Slide(Distance);
    }

    protected override void OnUnchecked(System.Windows.RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        Slide(0);
    }

    private void Slide(double x)
    {
        if (_thumb is null)
            return;
        if (IsLoaded)
            Motion.Slide(_thumb, x);
        else
            _thumb.X = x;
    }
}
