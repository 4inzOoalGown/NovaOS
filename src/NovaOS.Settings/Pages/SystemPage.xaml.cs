using System.Windows;
using NovaOS.Core.Localization;
using NovaOS.Native.Hardware;
using NovaOS.Native.Windows;

namespace NovaOS.Settings.Pages;

public partial class SystemPage
{
    public SystemPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Fill();
    }

    private void Fill()
    {
        var unknown = Texts.Get("system.unknown");
        var graphics = SystemFacts.GraphicsCards();
        var facts = new List<KeyValuePair<string, string>>
        {
            new(Texts.Get("system.name"), Environment.MachineName),
            new(Texts.Get("system.windows"), SystemFacts.WindowsVersion()),
            new(Texts.Get("system.processor"), $"{SystemFacts.Processor() ?? unknown} ({Texts.Format("system.threads", Environment.ProcessorCount)})"),
            new(Texts.Get("system.graphics"), graphics.Count > 0 ? string.Join(Environment.NewLine, graphics) : unknown),
        };
        foreach (var monitor in Monitors.All())
            facts.Add(new(Texts.Get(monitor.IsPrimary ? "system.mainmonitor" : "system.monitor"),
                Texts.Format("system.resolution", monitor.Bounds.Width, monitor.Bounds.Height, Math.Round(monitor.Scale * 100))));
        Facts.ItemsSource = facts;
    }

    private void OnWindows(object sender, RoutedEventArgs e) => ((SettingsViewModel)DataContext).Shell.Open("ms-settings:about");
}
