using System.Windows;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Settings;
using NovaOS.Settings.Pages;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Desktop;

// Ersteinrichtung in vier Schritten
public partial class WelcomeWindow
{
    private static readonly string[] Titles = ["welcome.title", "welcome.look", "welcome.place", "welcome.ready"];
    private readonly INovaShell _shell;
    private readonly SettingsViewModel _model;
    private int _step;

    public WelcomeWindow(INovaShell shell)
    {
        _shell = shell;
        _model = new SettingsViewModel(shell);
        InitializeComponent();
        DataContext = _model;
        Colors.ItemsSource = AppearancePage.Accents;
        Autostart.IsChecked = shell.System.Startup.StartsNova(shell.System.Program);
        shell.Settings.Changed += OnChanged;
        Closed += (_, _) =>
        {
            shell.Settings.Changed -= OnChanged;
            _model.Detach();
        };
        Show(0);
    }

    private void OnChanged(object? section, string? property) => Show(_step);

    private void Show(int step)
    {
        var moved = step != _step;
        _step = step;
        Step.Text = Texts.Format("welcome.step", step + 1, Titles.Length);
        Heading.Text = Texts.Get(Titles[step]);
        for (var index = 0; index < Titles.Length; index++)
            Steps.Children[index].Visibility = index == step ? Visibility.Visible : Visibility.Collapsed;
        var settings = _shell.Settings.Current;
        EdgeRow.Visibility = Seen(NovaModules.IsOn(settings, NovaModule.Dock));
        IconsRow.Visibility = Seen(NovaModules.IsOn(settings, NovaModule.Desktop));
        StartRow.Visibility = Seen(NovaModules.IsOn(settings, NovaModule.Launcher));
        BackButton.Visibility = Seen(step > 0);
        SkipButton.Visibility = Seen(step < Titles.Length - 1);
        NextButton.Content = Texts.Get(step == Titles.Length - 1 ? "welcome.go" : "common.next");
        if (moved)
            Motion.Enter((FrameworkElement)Steps.Children[step], y: 8);
    }

    private static Visibility Seen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void OnNext(object sender, RoutedEventArgs e)
    {
        if (_step == Titles.Length - 1)
            Close();
        else
            Show(_step + 1);
    }

    private void OnBack(object sender, RoutedEventArgs e) => Show(_step - 1);

    private void OnSkip(object sender, RoutedEventArgs e) => Close();

    private void OnColor(object sender, RoutedEventArgs e) => _model.Appearance.Accent = (string)((FrameworkElement)sender).DataContext;

    private void OnAutostart(object sender, RoutedEventArgs e)
    {
        var system = _shell.System;
        system.Try(() => system.Startup.SetNova(system.Program, Autostart.IsChecked == true));
        Autostart.IsChecked = system.Startup.StartsNova(system.Program);
    }

    private void OnModules(object sender, RoutedEventArgs e) => _shell.OpenSettings("modules");
}
