using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using NovaOS.Core.Localization;
using NovaOS.UI.Controls;

namespace NovaOS.Settings.Pages;

public partial class BackupPage
{
    private bool _ready;

    public BackupPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Show();
    }

    private SettingsViewModel Model => (SettingsViewModel)DataContext;

    private void Show()
    {
        _ready = false;
        var system = Model.Shell.System;
        Autostart.IsChecked = system.Startup.StartsNova(system.Program);
        var count = system.Changes.Entries.Count + system.Startup.Parked.Count;
        ChangesButton.Content = count == 0 ? Texts.Get("changes.none") : Texts.Format("changes.undo.count", count);
        ChangesButton.IsEnabled = count > 0;
        _ready = true;
    }

    private void OnAutostart(object sender, RoutedEventArgs e)
    {
        if (!_ready)
            return;
        var system = Model.Shell.System;
        system.Try(() => system.Startup.SetNova(system.Program, Autostart.IsChecked == true));
        Show();
    }

    private void OnChanges(object sender, RoutedEventArgs e)
    {
        if (!NovaDialog.Confirm(Texts.Get("changes.title"), Texts.Get("changes.confirm"), Texts.Get("changes.undo")))
            return;
        var system = Model.Shell.System;
        var kept = 0;
        system.Try(() => kept = system.Changes.RestoreAll().Kept);
        system.Try(() => kept += system.Startup.EnableAll().Kept);
        if (kept > 0)
            NovaDialog.Inform(Texts.Get("changes.title"), Texts.Format("changes.kept", kept));
        Show();
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "JSON|*.json", FileName = $"NovaOS {DateTime.Now:yyyy-MM-dd}.json" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            Try(() => Model.Shell.Settings.Export(dialog.FileName));
    }

    private void OnImport(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            Try(() => Model.Shell.Settings.Import(dialog.FileName));
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        if (!NovaDialog.Confirm(Texts.Get("backup.reset"), Texts.Get("backup.reset.confirm"), Texts.Get("backup.reset.button")))
            return;
        Model.Shell.Settings.Reset();
        Model.Shell.Apps.PinDefaults();
    }

    private void OnFolder(object sender, RoutedEventArgs e) =>
        Model.Shell.Open(Path.GetDirectoryName(Model.Shell.Settings.FilePath)!);

    private void OnExit(object sender, RoutedEventArgs e) => Model.Shell.Exit();

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            NovaDialog.Inform(Texts.Get("backup.failed"), error is JsonException ? Texts.Get("backup.invalid") : error.Message);
        }
    }
}
