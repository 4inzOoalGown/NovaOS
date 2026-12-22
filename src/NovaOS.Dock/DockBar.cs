using System.Windows;
using System.Windows.Controls;

namespace NovaOS.Dock;

// Anordnung von Anwendungen und Status
public sealed class DockBar : Panel
{
    public static readonly DependencyProperty IsVerticalProperty = Register(nameof(IsVertical));
    public static readonly DependencyProperty IsCenteredProperty = Register(nameof(IsCentered));

    public bool IsVertical { get => (bool)GetValue(IsVerticalProperty); set => SetValue(IsVerticalProperty, value); }
    public bool IsCentered { get => (bool)GetValue(IsCenteredProperty); set => SetValue(IsCenteredProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        if (InternalChildren.Count < 2)
            return default;
        var (apps, status) = (InternalChildren[0], InternalChildren[1]);
        status.Measure(available);
        apps.Measure(IsVertical
            ? new Size(available.Width, Math.Max(0, available.Height - status.DesiredSize.Height))
            : new Size(Math.Max(0, available.Width - status.DesiredSize.Width), available.Height));
        return new Size(
            double.IsInfinity(available.Width) ? apps.DesiredSize.Width + status.DesiredSize.Width : available.Width,
            double.IsInfinity(available.Height) ? apps.DesiredSize.Height + status.DesiredSize.Height : available.Height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (InternalChildren.Count < 2)
            return final;
        var (apps, status) = (InternalChildren[0], InternalChildren[1]);
        if (IsVertical)
        {
            var length = Math.Min(apps.DesiredSize.Height, final.Height - status.DesiredSize.Height);
            apps.Arrange(new Rect(0, Start(final.Height, length, status.DesiredSize.Height), final.Width, Math.Max(0, length)));
            status.Arrange(new Rect(0, final.Height - status.DesiredSize.Height, final.Width, status.DesiredSize.Height));
        }
        else
        {
            var length = Math.Min(apps.DesiredSize.Width, final.Width - status.DesiredSize.Width);
            apps.Arrange(new Rect(Start(final.Width, length, status.DesiredSize.Width), 0, Math.Max(0, length), final.Height));
            status.Arrange(new Rect(final.Width - status.DesiredSize.Width, 0, status.DesiredSize.Width, final.Height));
        }
        return final;
    }

    private double Start(double total, double length, double reserved) =>
        IsCentered ? Math.Max(0, Math.Min((total - length) / 2, total - reserved - length)) : 0;

    private static DependencyProperty Register(string name) => DependencyProperty.Register(name, typeof(bool), typeof(DockBar),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));
}
