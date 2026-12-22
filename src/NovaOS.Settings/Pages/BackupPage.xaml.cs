using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using NovaOS.Core.Changes;
using NovaOS.Core.Localization;
using NovaOS.Core.Restore;
using NovaOS.Native.Updates;
using NovaOS.UI.Controls;

namespace NovaOS.Settings.Pages;

public sealed record JournalRow(string Title, string Values, string Place, string Time);

public partial class BackupPage
{
    private const int FewSnapshots = 3, JournalLength = 100;
    private bool _ready, _allSnapshots, _journalOpen;

    public BackupPage()
    {
        InitializeComponent();
        WindowsChanges? watched = null;
        Loaded += (_, _) =>
        {
            Show();
            watched = Model.Shell.System.Changes;
            watched.Changed += Show;
        };
        Unloaded += (_, _) =>
        {
            if (watched is not null)
                watched.Changed -= Show;
        };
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
        if (Model.Shell.IsSafeMode)
            (SafeRow.Title, SafeRow.Description) = (Texts.Get("restore.normal"), Texts.Get("restore.normal.info"));
        ShowOpen();
        ShowJournal();
        ShowSnapshots();
        _ready = true;
    }

    // Einzelne Änderungen
    private void ShowOpen()
    {
        Open.Children.Clear();
        var system = Model.Shell.System;
        foreach (var group in system.Changes.Entries.OrderByDescending(entry => entry.Time).GroupBy(entry => ChangeNames.Group(entry.Key, entry.Name)))
        {
            var entries = group.ToList();
            var values = entries.Count == 1 ? $"{ChangeNames.Value(entries[0].Original)} → {ChangeNames.Value(entries[0].Current)}" : Texts.Format("journal.values", entries.Count);
            AddOpen(group.Key, $"{values}  ·  {Time(entries[0].Time.ToLocalTime())}", () => system.Changes.Restore(entries).Kept == 0);
        }
        foreach (var parked in system.Startup.Parked)
            AddOpen(Texts.Format("journal.startup", parked.Name), Texts.Get("journal.parked"), () => system.Startup.Enable(parked));
    }

    private void AddOpen(string title, string info, Func<bool> restore)
    {
        var button = new Button { Content = Texts.Get("changes.undo") };
        AutomationProperties.SetName(button, $"{Texts.Get("changes.undo")}: {title}");
        button.Click += (_, _) =>
        {
            var restored = true;
            if (Model.Shell.System.Try(() => restored = restore()) && !restored)
                NovaDialog.Inform(title, Texts.Get("changes.kept.one"));
            Show();
        };
        Open.Children.Add(new SettingRow { Title = title, Description = info, Content = button });
    }

    // Verlauf
    private void ShowJournal()
    {
        var entries = Model.Shell.System.Journal.Entries;
        JournalButton.IsEnabled = entries.Count > 0;
        JournalButton.Content = entries.Count == 0 ? Texts.Get("journal.none") : _journalOpen ? Texts.Get("journal.hide") : Texts.Format("journal.show", entries.Count);
        JournalFrame.Visibility = _journalOpen && entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Journal.ItemsSource = !_journalOpen ? null : entries.Take(JournalLength).Select(entry => new JournalRow(ChangeNames.Title(entry.Key, entry.Name),
            $"{entry.Name}: {ChangeNames.Value(entry.Before)} → {ChangeNames.Value(entry.After)}", $"{entry.Key} · {entry.Name}", Time(entry.Time.ToLocalTime()))).ToList();
    }

    private void OnJournal(object sender, RoutedEventArgs e)
    {
        _journalOpen = !_journalOpen;
        ShowJournal();
    }

    // Automatische Sicherungen
    private void ShowSnapshots()
    {
        Snapshots.Children.Clear();
        var all = Model.Shell.Settings.Snapshots?.List() ?? [];
        foreach (var snapshot in all.Take(_allSnapshots ? all.Count : FewSnapshots))
        {
            var button = new Button { Content = Texts.Get("restore.snapshots.use") };
            var title = Time(snapshot.Time);
            AutomationProperties.SetName(button, $"{Texts.Get("restore.snapshots.use")}: {title}");
            button.Click += (_, _) =>
            {
                if (!NovaDialog.Confirm(Texts.Get("restore.snapshots.use"), Texts.Format("restore.snapshots.confirm", title), Texts.Get("restore.snapshots.use")))
                    return;
                Try(() => Model.Shell.Settings.Restore(snapshot));
                ShowSnapshots();
            };
            Snapshots.Children.Add(new SettingRow { Title = title, Description = Texts.Get($"restore.reason.{snapshot.Reason.ToString().ToLowerInvariant()}"), Content = button });
        }
        AllSnapshots.Visibility = all.Count > FewSnapshots ? Visibility.Visible : Visibility.Collapsed;
        AllSnapshots.Content = _allSnapshots ? Texts.Get("restore.snapshots.fewer") : Texts.Format("restore.snapshots.all", all.Count);
    }

    private void OnAllSnapshots(object sender, RoutedEventArgs e)
    {
        _allSnapshots = !_allSnapshots;
        ShowSnapshots();
    }

    private void OnSnapshot(object sender, RoutedEventArgs e)
    {
        var settings = Model.Shell.Settings;
        var saved = settings.Snapshots?.Save(settings.Current, SnapshotReason.Manual, DateTime.Now) == true;
        SnapshotButton.Content = Texts.Get(saved ? "restore.snapshots.done" : "restore.snapshots.same");
        ShowSnapshots();
    }

    // Wiederherstellungspunkt von Windows
    private async void OnPoint(object sender, RoutedEventArgs e)
    {
        PointButton.IsEnabled = false;
        PointRow.Description = Texts.Get("restore.point.running");
        var result = await AdminTasks.CreateRestorePointAsync(Model.Shell.System.Program);
        PointRow.Description = Texts.Get($"restore.point.{result.ToString().ToLowerInvariant()}");
        PointButton.IsEnabled = true;
    }

    private void OnProtection(object sender, RoutedEventArgs e) => Model.Shell.Open("SystemPropertiesProtection.exe");

    private void OnSystemRestore(object sender, RoutedEventArgs e) => Model.Shell.Open("rstrui.exe");

    private void OnSafe(object sender, RoutedEventArgs e) => Model.Shell.RestartNova(safe: !Model.Shell.IsSafeMode);

    // Vollständig entfernen
    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (Model.Shell.System.Setup is not null)
        {
            Model.Shell.OpenSetup(uninstall: true);
            return;
        }
        var folder = Path.GetDirectoryName(Model.Shell.System.Program);
        if (!NovaDialog.Confirm(Texts.Get("restore.remove"), Texts.Format("restore.remove.confirm", folder), Texts.Get("restore.remove.button")))
            return;
        Model.Shell.Remove(NovaDialog.Confirm(Texts.Get("restore.remove.data"), Texts.Get("restore.remove.data.info"), Texts.Get("restore.remove.data.button"), Texts.Get("restore.remove.data.keep")));
        if (IsLoaded)
            Show();
    }

    private static string Time(DateTime time) => time.ToString("g", Texts.Culture);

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
        var kept = Model.Shell.System.UndoAll().Kept;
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
        ShowSnapshots();
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        if (!NovaDialog.Confirm(Texts.Get("backup.reset"), Texts.Get("backup.reset.confirm"), Texts.Get("backup.reset.button")))
            return;
        Model.Shell.Settings.Reset();
        Model.Shell.Apps.PinDefaults();
        ShowSnapshots();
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
