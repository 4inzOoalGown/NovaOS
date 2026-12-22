using System.Windows;
using System.Windows.Controls;
using NovaOS.Core.Changes;
using NovaOS.Core.Localization;
using NovaOS.Native.Changes;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public partial class EnergyPage
{
    private static readonly int[] Minutes = [1, 5, 10, 15, 30, 60, 120, 0];

    public EnergyPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Show();
    }

    private INovaShell Shell => ((SettingsViewModel)DataContext).Shell;

    private void Show()
    {
        var plans = PowerPlans.List();
        var current = PowerPlans.Current();
        Plans.Children.Clear();
        Times.Children.Clear();
        Missing.Visibility = current is null ? Visibility.Visible : Visibility.Collapsed;
        Controls.Visibility = current is null ? Visibility.Collapsed : Visibility.Visible;
        if (current is not { } active)
            return;
        foreach (var plan in plans)
        {
            var choice = new RadioButton { Content = plan.Name, GroupName = "Plan", IsChecked = plan.Id == active };
            choice.SetResourceReference(StyleProperty, "Nova.Segment");
            choice.Click += (_, _) => Set("", PowerPlans.Active, new StoredValue("Guid", plan.Id.ToString()));
            Plans.Children.Add(choice);
        }
        foreach (var name in PowerPlans.Times.Where(name => Shell.Status.HasBattery || name.EndsWith("ac", StringComparison.Ordinal)))
            if (Shell.System.Changes.Read(PowerPlans.Key + active, name) is { } value && long.TryParse(value.Data, out var seconds))
                Times.Children.Add(Row(active, name, seconds));
    }

    private SettingRow Row(Guid plan, string name, long seconds)
    {
        var steps = Minutes.Contains((int)(seconds / 60)) && seconds % 60 == 0 ? Minutes : [.. Minutes.Prepend((int)(seconds / 60))];
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var minutes in steps)
        {
            var choice = new RadioButton
            {
                Content = minutes == 0 ? Texts.Get("energy.never") : minutes < 60 ? Texts.Format("energy.minutes", minutes) : Texts.Format("energy.hours", minutes / 60),
                GroupName = name, IsChecked = minutes * 60L == seconds || (seconds % 60 != 0 && minutes == steps[0]),
            };
            choice.SetResourceReference(StyleProperty, "Nova.Segment");
            choice.Padding = new Thickness(8, 7, 8, 7);
            choice.Click += (_, _) => Set(plan.ToString(), name, StoredValue.Number(minutes * 60L));
            panel.Children.Add(choice);
        }
        var frame = new Border { Child = panel };
        frame.SetResourceReference(StyleProperty, "Nova.Segments");
        return new SettingRow
        {
            Icon = name.StartsWith("display", StringComparison.Ordinal) ? "display" : "moon",
            Title = Texts.Get(name.StartsWith("display", StringComparison.Ordinal) ? "energy.display" : "energy.sleep"),
            Description = Texts.Get(name.EndsWith("ac", StringComparison.Ordinal) ? "energy.mains" : "energy.battery"), Content = frame,
        };
    }

    private void Set(string plan, string name, StoredValue value)
    {
        Shell.System.Try(() => Shell.System.Changes.Set(PowerPlans.Key + plan, name, value));
        Show();
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        Shell.System.Try(() =>
        {
            foreach (var entry in Shell.System.Changes.Entries.Where(entry => entry.Key.StartsWith(PowerPlans.Key, StringComparison.Ordinal)).ToArray())
                Shell.System.Changes.Restore(entry.Key, entry.Name);
        });
        Show();
    }

    private void OnWindows(object sender, RoutedEventArgs e) => Shell.Open("ms-settings:powersleep");
}
