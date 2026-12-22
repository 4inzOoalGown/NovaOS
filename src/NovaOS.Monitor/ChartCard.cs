using System.Windows;
using System.Windows.Controls;
using NovaOS.Core.Monitoring;
using NovaOS.UI.Controls;

namespace NovaOS.Monitor;

// Karte mit Messwert und Verlauf
public sealed class ChartCard : Border
{
    private readonly TextBlock _value = new() { HorizontalAlignment = HorizontalAlignment.Right };
    private readonly LineChart _chart = new() { Height = 120, Margin = new(0, 14, 0, 0) };
    private readonly Series _series = new(60);

    public ChartCard(string title)
    {
        Margin = new Thickness(0, 0, 10, 10);
        SetResourceReference(StyleProperty, "Nova.CardFrame");
        var heading = new TextBlock { Text = title };
        heading.SetResourceReference(StyleProperty, "Nova.Subtitle");
        _value.SetResourceReference(StyleProperty, "Nova.Body");
        _chart.SetResourceReference(LineChart.StrokeProperty, "Nova.AccentText");
        _chart.SetResourceReference(LineChart.GridProperty, "Nova.Border");
        var head = new DockPanel();
        DockPanel.SetDock(_value, Dock.Right);
        head.Children.Add(_value);
        head.Children.Add(heading);
        Child = new StackPanel { Children = { head, _chart } };
    }

    // minimum = kleinste Obergrenze bei freier Skala, null = Prozent
    public void Add(double? value, string text, double? minimum = null)
    {
        _series.Add(value);
        _value.Text = text;
        _chart.Show(_series, minimum is { } low ? Series.Scale(_series.Peak, low) : 100);
    }
}
