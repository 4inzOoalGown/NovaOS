using System.Windows;
using System.Windows.Controls;
using NovaOS.Core.Changes;
using NovaOS.Core.Localization;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public partial class PrivacyPage
{
    private static readonly (string Text, string Page)[] Permissions =
        [("camera", "webcam"), ("microphone", "microphone"), ("location", "location"), ("diagnostics", "feedback"), ("contacts", "contacts"), ("files", "broadfilesystemaccess")];

    private readonly Dictionary<PrivacyItem, NovaSwitch> _switches = [];
    private bool _updating;

    public PrivacyPage()
    {
        InitializeComponent();
        foreach (var item in Privacy.Items)
        {
            var toggle = new NovaSwitch();
            System.Windows.Automation.AutomationProperties.SetName(toggle, Texts.Get($"privacy.{item.Id}"));
            toggle.Checked += (_, _) => Set(item, true);
            toggle.Unchecked += (_, _) => Set(item, false);
            _switches[item] = toggle;
            Rows.Children.Add(new SettingRow { Icon = item.Icon, Title = Texts.Get($"privacy.{item.Id}"), Description = Texts.Get($"privacy.{item.Id}.info"), Content = toggle });
        }
        foreach (var (text, page) in Permissions)
        {
            var button = new Button { Content = Texts.Get($"permission.{text}"), Margin = new Thickness(0, 0, 8, 8) };
            button.Click += (_, _) => Shell.Open($"ms-settings:privacy-{page}");
            Links.Children.Add(button);
        }
        Loaded += (_, _) => Show();
    }

    private INovaShell Shell => ((SettingsViewModel)DataContext).Shell;

    private void Show()
    {
        _updating = true;
        foreach (var (item, toggle) in _switches)
            toggle.IsChecked = Privacy.IsPrivate(Shell.System.Changes, item);
        _updating = false;
    }

    private void Set(PrivacyItem item, bool isPrivate)
    {
        if (_updating)
            return;
        Shell.System.Try(() => Privacy.Set(Shell.System.Changes, item, isPrivate));
        Show();
    }

    private void OnAll(object sender, RoutedEventArgs e)
    {
        if (!NovaDialog.Confirm(Texts.Get("privacy.all"), Texts.Get("privacy.all.info"), Texts.Get("privacy.all")))
            return;
        Shell.System.Try(() =>
        {
            foreach (var item in Privacy.Items)
                Privacy.Set(Shell.System.Changes, item, true);
        });
        Show();
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        Shell.System.Try(() =>
        {
            foreach (var value in Privacy.Items.SelectMany(item => item.Values))
                Shell.System.Changes.Restore(value.Key, value.Name);
        });
        Show();
    }
}
