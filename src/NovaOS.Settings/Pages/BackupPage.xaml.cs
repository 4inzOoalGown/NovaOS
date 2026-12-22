using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using NovaOS.Core.Localization;
using NovaOS.UI.Controls;

namespace NovaOS.Settings.Pages;

public partial class BackupPage
{
    public BackupPage() => InitializeComponent();

    private SettingsViewModel Model => (SettingsViewModel)DataContext;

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
