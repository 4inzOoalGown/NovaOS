using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Settings.Pages;

public partial class ModulesPage
{
    public ModulesPage()
    {
        InitializeComponent();
        SettingsStore? watched = null;
        Loaded += (_, _) =>
        {
            Show();
            watched = Model.Shell.Settings;
            watched.Changed += OnChanged;
        };
        Unloaded += (_, _) =>
        {
            if (watched is not null)
                watched.Changed -= OnChanged;
        };
    }

    private SettingsViewModel Model => (SettingsViewModel)DataContext;

    private void OnChanged(object? section, string? property)
    {
        if (section is null or ModuleSettings || property == nameof(DockSettings.Enabled) || property == nameof(AppearanceSettings.Language))
            Show();
    }

    private void Show()
    {
        Installed.Visibility = Model.Shell.System.Setup is null ? Visibility.Collapsed : Visibility.Visible;
        Rows.Children.Clear();
        foreach (var module in NovaModules.All)
        {
            var title = ModuleInfo.Title(module);
            Rows.Children.Add(new SettingRow { Icon = ModuleInfo.Icon(module), Title = title, Description = ModuleInfo.Description(module), Content = Control(module, title) });
        }
    }

    private FrameworkElement Control(NovaModule module, string title)
    {
        if (NovaModules.IsRequired(module))
        {
            var note = new TextBlock { Text = Texts.Get("modules.required"), VerticalAlignment = VerticalAlignment.Center };
            note.SetResourceReference(StyleProperty, "Nova.Caption");
            return note;
        }
        var button = new NovaSwitch { IsChecked = NovaModules.IsOn(Model.Shell.Settings.Current, module) };
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) =>
        {
            if (NovaModules.Set(Model.Shell.Settings.Current, module, button.IsChecked == true))
                return;
            NovaDialog.Inform(title, Texts.Get("modules.last"));
            Show();
        };
        return button;
    }

    private void OnSetup(object sender, RoutedEventArgs e) => Model.Shell.OpenSetup(uninstall: false);
}
