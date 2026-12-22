using System.Windows.Controls;
using System.Windows.Data;
using NovaOS.Settings.Pages;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Settings;

public partial class SettingsWindow
{
    private readonly SettingsViewModel _model;

    public SettingsWindow(INovaShell shell)
    {
        _model = new SettingsViewModel(shell);
        InitializeComponent();
        DataContext = _model;
        Closed += (_, _) => _model.Detach();
        foreach (var page in SettingsViewModel.Pages)
        {
            var title = new TextBlock { VerticalAlignment = System.Windows.VerticalAlignment.Center };
            title.SetBinding(TextBlock.TextProperty, TitleOf(page));
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new NovaIcon { Kind = page.Icon, Margin = new(0, 0, 14, 0) });
            row.Children.Add(title);
            var item = new ListBoxItem { Content = row, Tag = page };
            item.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty, TitleOf(page));
            Navigation.Items.Add(item);
        }
        ShowPage(null);
    }

    public void ShowPage(string? id)
    {
        var index = Navigation.Items.Cast<ListBoxItem>().ToList().FindIndex(item => ((PageLink)item.Tag).Id == id);
        if (index >= 0 || Navigation.SelectedIndex < 0)
            Navigation.SelectedIndex = Math.Max(0, index);
    }

    private void OnPage(object sender, SelectionChangedEventArgs e)
    {
        if (Navigation.SelectedItem is not ListBoxItem { Tag: PageLink page })
            return;
        Heading.SetBinding(TextBlock.TextProperty, TitleOf(page));
        Host.Content = page.Id switch
        {
            "appearance" => new AppearancePage(),
            "desktop" => new DesktopPage(),
            "dock" => new DockPage(),
            "windows" => new WindowsPage(),
            "launcher" => new LauncherPage(),
            "explorer" => new ExplorerPage(),
            "notifications" => new NotificationsPage(),
            "system" => new SystemPage(),
            "control" => new ControlPage(),
            "privacy" => new PrivacyPage(),
            "energy" => new EnergyPage(),
            "clean" => new CleanPage(),
            "backup" => new BackupPage(),
            _ => new AboutPage(),
        };
        Scroll.ScrollToTop();
        Motion.Enter((UserControl)Host.Content, y: 8);
    }

    private static Binding TitleOf(PageLink page) => new($"[page.{page.Id}]") { Source = Localizer.Instance };
}
