using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Settings;
using NovaOS.Core.Updates;
using NovaOS.Desktop;
using NovaOS.Native.Updates;
using NovaOS.Settings;
using NovaOS.Settings.Pages;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.Update;

namespace NovaOS.IntegrationTests;

// Ersatz für Windows Update
internal sealed class MemoryUpdates : IUpdateSource
{
    public Task<IReadOnlyList<UpdateItem>> SearchAsync() => Task.FromResult<IReadOnlyList<UpdateItem>>(
    [
        new("1", "Kumulatives Update für Windows 11 (Testeintrag)", UpdateKind.Security) { Article = "KB0000001", Size = 700L << 20, NeedsRestart = true, Link = "https://support.microsoft.com/" },
        new("2", "Security Intelligence-Update (Testeintrag)", UpdateKind.Definition) { Article = "KB0000002", Size = 5L << 20, IsDownloaded = true },
        new("3", "Vorschauupdate (Testeintrag)", UpdateKind.Quality) { IsOptional = true, Size = 600L << 20 },
        new("4", "Audiotreiber (Testeintrag)", UpdateKind.Driver) { Maker = "Beispiel GmbH", IsOptional = true, Size = 40L << 20 },
    ]);

    public Task<IReadOnlyList<UpdateRecord>> HistoryAsync(int count) => Task.FromResult<IReadOnlyList<UpdateRecord>>(
    [
        new("Update eins (Testeintrag)", new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc), UpdateOutcome.Installed, false, 0),
        new("Update zwei (Testeintrag)", new DateTime(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc), UpdateOutcome.Failed, false, unchecked((int)0x80070643)),
    ]);

    public Task<UpdateStatus> StatusAsync() => Task.FromResult(new UpdateStatus(true, new DateTime(2026, 12, 22, 7, 0, 0, DateTimeKind.Utc), null));
}

internal sealed class MemoryWeb(HttpStatusCode code, string body) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
        Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
}

public sealed class UpdateTests
{
    [Fact]
    public async Task Windows_Update_answers_or_reports_a_clear_error()
    {
        var agent = new WindowsUpdateAgent();
        try
        {
            await agent.StatusAsync();
            await agent.HistoryAsync(5);
        }
        catch (UpdateException error)
        {
            Assert.NotEqual(0, error.Code);
            Assert.Skip($"Windows Update ist hier nicht vorhanden ({error.Message})");
        }
    }

    [Fact]
    public void Elevated_tasks_refuse_unknown_values()
    {
        Assert.Equal(AdminResult.Refused, AdminTasks.Run(StartOptions.Parse(["--policies=NoAutoUpdate=1"])));
        Assert.Equal(AdminResult.Refused, AdminTasks.Run(StartOptions.Parse(["--policies"])));
    }

    [Fact]
    public async Task Rules_are_applied_only_on_request_and_can_be_undone()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                var values = new MemoryValues();
                var web = new MemoryWeb(HttpStatusCode.OK, """[{"tag_name":"v9.0.0","html_url":"https://github.com/4inzOoalGown/NovaOS/releases/tag/v9.0.0","draft":false}]""");
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: true, Dispatcher.CurrentDispatcher, values: values, updates: new MemoryUpdates(), web: web);
                await shell.StartAsync(null);
                shell.Settings.Current.Appearance.Language = LanguageMode.German;
                shell.OpenTool(NovaTool.Update);
                var window = Application.Current.Windows.OfType<UpdateWindow>().Single();
                StoreTests.Click(window.SearchButton);
                Assert.True(await WpfHost.Until(() => window.Items.Children.OfType<SettingRow>().Count() == 4), "Updates fehlen");
                await Task.Delay(300);
                InterfaceTests.Save("Update", window);

                window.ShowPage("history");
                Assert.True(await WpfHost.Until(() => window.History.Items.Count == 2), "Verlauf fehlt");
                await Task.Delay(200);
                InterfaceTests.Save("Update Verlauf", window);

                window.ShowPage("control");
                await Task.Delay(200);
                Assert.False(window.ApplyButton.IsEnabled);
                StoreTests.Click(window.Quality.Children.OfType<RadioButton>().Single(choice => (int)choice.Tag == 7));
                StoreTests.Click(window.Drivers, change: true);
                StoreTests.Click(window.PauseButton);
                Assert.Empty(values.Values);
                Assert.True(window.ApplyButton.IsEnabled);
                await Task.Delay(200);
                InterfaceTests.Save("Update Regeln", window);
                StoreTests.Click(window.ApplyButton);
                Assert.False(window.ApplyButton.IsEnabled);
                Assert.Equal((7, true, DateOnly.FromDateTime(DateTime.Now)), (shell.Updates.Choice.QualityDays, shell.Updates.Choice.NoDrivers, shell.Updates.Choice.PausedSince));

                shell.OpenSettings("backup");
                await Task.Delay(400);
                var settings = Application.Current.Windows.OfType<SettingsWindow>().Single();
                var backup = settings.FindVisualChildren<BackupPage>().Single();
                Button Named(string name) => backup.FindVisualChildren<Button>().Single(button => button.Name == name);
                Assert.Single(backup.Open.Children);
                Assert.Equal(6, shell.System.Changes.Entries.Count);
                StoreTests.Click(Named("JournalButton"));
                await Task.Delay(200);
                InterfaceTests.Save("Sicherung", settings);
                backup.JournalFrame.BringIntoView();
                await Task.Delay(300);
                InterfaceTests.Save("Sicherung Protokoll", settings);
                backup.PointRow.BringIntoView();
                await Task.Delay(300);
                settings.FindVisualChildren<ScrollViewer>().First(viewer => viewer.Content is DependencyObject && viewer.IsAncestorOf(backup)).ScrollToBottom();
                await Task.Delay(300);
                InterfaceTests.Save("Sicherung Ende", settings);

                StoreTests.Click(window.UndoButton);
                Assert.Empty(values.Values);
                Assert.Empty(backup.Open.Children);
                Assert.Equal(12, shell.System.Journal.Entries.Count);

                window.PlanTime.Text = "25:00";
                StoreTests.Click(window.PlanButton);
                Assert.Null(shell.Updates.Plan.Time);
                window.PlanTime.Text = "03:00";
                StoreTests.Click(window.PlanButton);
                Assert.Equal(3, shell.Updates.Plan.Time?.Hour);
                StoreTests.Click(window.PlanButton);
                Assert.Null(shell.Updates.Plan.Time);

                window.ShowPage("nova");
                StoreTests.Click(window.NovaButton);
                Assert.True(await WpfHost.Until(() => window.NovaText.Text.Contains("9.0.0")), "Version fehlt");
                InterfaceTests.Save("Update NovaOS", window);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Removal_restores_windows_first()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                var values = new MemoryValues();
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: true, Dispatcher.CurrentDispatcher, values: values);
                await shell.StartAsync(null);
                Privacy.Set(shell.System.Changes, Privacy.Items[0], true);
                shell.System.Startup.SetNova(shell.System.Program, true);
                Assert.Equal(2, values.Values.Count);
                Assert.Equal((true, 0), shell.System.UndoAll());
                shell.System.Startup.SetNova(shell.System.Program, false);
                Assert.Empty(values.Values);
                Assert.False(shell.DeleteData);

                var shown = new List<string>();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                timer.Tick += (_, _) =>
                {
                    if (Application.Current.Windows.OfType<NovaDialog>().FirstOrDefault(dialog => dialog.IsVisible) is { } dialog)
                        shown.AddRange(dialog.FindVisualChildren<TextBlock>().Select(text => text.Text));
                };
                timer.Start();
                Assert.True(NovaDialog.ConfirmAfter("Test", "update.restart.countdown", "OK", TimeSpan.FromSeconds(2)));
                timer.Stop();
                Assert.Contains(shown, text => text.Contains("0:01"));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
