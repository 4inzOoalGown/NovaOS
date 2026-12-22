using System.Windows;
using System.Windows.Media;

namespace NovaOS.UI.Controls;

// Stern mit Umlaufbahn
public sealed class NovaLogo : FrameworkElement
{
    private const double Grid = 64;

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(NovaLogo), new FrameworkPropertyMetadata(28.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Geometry Star = Parse("M32 7 C33.6 23.5 40.5 30.4 57 32 C40.5 33.6 33.6 40.5 32 57 C30.4 40.5 23.5 33.6 7 32 C23.5 30.4 30.4 23.5 32 7 Z");
    private static readonly Geometry OrbitBack = Parse("M6 47 A30 10 -30 0 1 58 17");
    private static readonly Geometry OrbitFront = Parse("M6 47 A30 10 -30 0 0 58 17");
    private static readonly Brush Violet = Freeze("#8B5CF6"), Cyan = Freeze("#22D3EE");
    private static readonly Pen CyanPen = CreatePen(Cyan);

    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    protected override Size MeasureOverride(Size available) => new(Size, Size);

    protected override void OnRender(DrawingContext context)
    {
        context.PushTransform(new TranslateTransform((ActualWidth - Size) / 2, (ActualHeight - Size) / 2));
        context.PushTransform(new ScaleTransform(Size / Grid, Size / Grid));
        context.DrawGeometry(null, CyanPen, OrbitBack);
        context.DrawGeometry(Violet, null, Star);
        context.DrawGeometry(null, CyanPen, OrbitFront);
        context.Pop();
        context.Pop();
    }

    private static Geometry Parse(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }

    private static Brush Freeze(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Brush brush)
    {
        var pen = new Pen(brush, 3.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }
}
