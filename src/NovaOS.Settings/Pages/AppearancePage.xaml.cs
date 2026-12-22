using System.Windows;
using System.Windows.Controls;
using NovaOS.Core.Appearance;

namespace NovaOS.Settings.Pages;

public partial class AppearancePage
{
    private static readonly string[] Accents = ["#8B5CF6", "#6366F1", "#3B82F6", "#22D3EE", "#10B981", "#F59E0B", "#F43F5E"];

    public AppearancePage()
    {
        InitializeComponent();
        Colors.ItemsSource = Accents;
        DataContextChanged += (_, _) => Custom.Text = Model?.Appearance.Accent ?? "";
    }

    private SettingsViewModel? Model => DataContext as SettingsViewModel;

    private void OnColor(object sender, RoutedEventArgs e) => Custom.Text = (string)((FrameworkElement)sender).DataContext;

    private void OnCustom(object sender, TextChangedEventArgs e)
    {
        if (Model is { } model && NovaColor.TryParse(Custom.Text, out var color))
            model.Appearance.Accent = color.ToString();
    }
}
