using System.Windows;
using System.Windows.Media;
using NovaOS.Core.Monitoring;

namespace NovaOS.UI.Controls;

// Verlauf einer Messreihe
public sealed class LineChart : FrameworkElement
{
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(LineChart), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridProperty = DependencyProperty.Register(
        nameof(Grid), typeof(Brush), typeof(LineChart), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private Series? _series;
    private double _maximum = 100;

    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public Brush Grid { get => (Brush)GetValue(GridProperty); set => SetValue(GridProperty, value); }

    public void Show(Series series, double maximum)
    {
        (_series, _maximum) = (series, maximum);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        var grid = new Pen(Grid, 1);
        for (var line = 0; line <= 4; line++)
            context.DrawLine(grid, new Point(0, Math.Round(height * line / 4) + 0.5), new Point(width, Math.Round(height * line / 4) + 0.5));
        if (_series is null || _series.Values.Count == 0 || _maximum <= 0)
            return;
        var step = width / Math.Max(1, _series.Capacity - 1);
        var x = width - step * (_series.Values.Count - 1);
        var pen = new Pen(Stroke, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        Point? last = null;
        foreach (var value in _series.Values)
        {
            Point? point = value is { } number ? new Point(x, height * (1 - Math.Clamp(number / _maximum, 0, 1))) : null;
            if (last is { } from && point is { } to)
                context.DrawLine(pen, from, to);
            last = point;
            x += step;
        }
    }
}
