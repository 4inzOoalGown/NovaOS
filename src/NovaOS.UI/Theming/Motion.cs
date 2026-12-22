using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NovaOS.UI.Theming;

// Alle Animationen
public static class Motion
{
    private static readonly IEasingFunction Ease = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });

    public static bool IsEnabled { get; set; } = true;

    // Einblenden mit kleiner Bewegung
    public static void Enter(FrameworkElement element, double x = 0, double y = 12, int milliseconds = 180)
    {
        if (!IsEnabled)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 1;
            element.RenderTransform = Transform.Identity;
            return;
        }
        var shift = new TranslateTransform();
        element.RenderTransform = shift;
        element.BeginAnimation(UIElement.OpacityProperty, Animate(0, 1, milliseconds));
        shift.BeginAnimation(TranslateTransform.XProperty, Animate(x, 0, milliseconds));
        shift.BeginAnimation(TranslateTransform.YProperty, Animate(y, 0, milliseconds));
    }

    public static void Slide(TranslateTransform transform, double x, int milliseconds = 140)
    {
        if (IsEnabled)
        {
            transform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, Length(milliseconds)) { EasingFunction = Ease });
            return;
        }
        transform.BeginAnimation(TranslateTransform.XProperty, null);
        transform.X = x;
    }

    public static void Zoom(ScaleTransform transform, double scale, int milliseconds = 120)
    {
        if (!IsEnabled)
            scale = 1;
        var animation = new DoubleAnimation(scale, Length(IsEnabled ? milliseconds : 0)) { EasingFunction = Ease };
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private static DoubleAnimation Animate(double from, double to, int milliseconds) =>
        new(from, to, Length(milliseconds)) { EasingFunction = Ease };

    private static Duration Length(int milliseconds) => new(TimeSpan.FromMilliseconds(milliseconds));

    private static T Freeze<T>(T item) where T : Freezable
    {
        item.Freeze();
        return item;
    }
}
