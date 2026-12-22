using System.Windows;
using System.Windows.Controls;
using NovaOS.Core.Localization;
using NovaOS.Core.Search;

namespace NovaOS.Settings.Pages;

// Seiten der Windows-Einstellungen nach Bereichen
public partial class ControlPage
{
    public ControlPage()
    {
        InitializeComponent();
        Show();
    }

    private void Show()
    {
        var filter = Filter.Text;
        bool Fits(SettingLink link) => string.IsNullOrWhiteSpace(filter)
            || Texts.Get(link.KeywordsKey).Split(',', StringSplitOptions.TrimEntries).Prepend(link.Title).Any(word => TextMatch.Score(word, filter) >= 550);
        var groups = SettingsIndex.Groups
            .Select(group => KeyValuePair.Create(Texts.Get(group.Key), group.Names.Select(SettingsIndex.Link).Where(Fits).ToList()))
            .Where(group => group.Value.Count > 0).ToList();
        Groups.ItemsSource = groups;
        Nothing.Visibility = groups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnFilter(object sender, TextChangedEventArgs e) => Show();

    private void OnLink(object sender, RoutedEventArgs e) =>
        ((SettingsViewModel)DataContext).Shell.Open(((SettingLink)((FrameworkElement)sender).DataContext).Target);
}
