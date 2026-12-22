using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Settings;
using NovaOS.Core.Store;
using NovaOS.Desktop;
using NovaOS.Native.Store;
using NovaOS.Store;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

// Ersatz für WinGet, damit Tests nichts installieren
internal sealed class MemoryPackages : IPackageSource
{
    private readonly List<StorePackage> _all =
    [
        new("Mozilla.Firefox", "Mozilla Firefox", "winget") { Available = "146.0" },
        new("Brave.Brave", "Brave", "winget") { Available = "1.85.0" },
        new("Vivaldi.Vivaldi", "Vivaldi", "winget") { Available = "7.7", Installed = "7.6", HasUpdate = true, Publisher = "Vivaldi Technologies AS." },
        new("7zip.7zip", "7-Zip", "winget") { Available = "25.01", Installed = "25.01", Publisher = "Igor Pavlov" },
        new(@"MSIX\Microsoft.VCLibs.140.00_x64__8wekyb3d8bbwe", "Microsoft Visual C++ Laufzeitpaket", "") { Installed = "14.0", Publisher = "Microsoft Platform Extensions" },
    ];

    public List<string> Ran { get; } = [];
    public TaskCompletionSource Gate { get; } = new();

    public Task<StoreResult> SearchAsync(string text, CancellationToken token) => Task.FromResult(new StoreResult(_all.Where(package => package.Source.Length > 0 && package.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList(), []));
    public Task<StoreResult> FindAsync(IReadOnlyList<string> ids, CancellationToken token) => Task.FromResult(new StoreResult(_all.Where(package => ids.Contains(package.Id)).ToList(), []));
    public Task<StoreResult> InstalledAsync(CancellationToken token) => Task.FromResult(new StoreResult(_all.Where(package => package.Installed is not null).ToList(), ["msstore"]));
    public Task<IReadOnlyList<StoreSource>> SourcesAsync(CancellationToken token) => Task.FromResult<IReadOnlyList<StoreSource>>(
    [
        new("winget", "winget", "https://cdn.winget.microsoft.com/cache") { IsPredefined = true, IsTrusted = true, Updated = new DateTime(2026, 12, 22, 8, 0, 0, DateTimeKind.Utc) },
        new("msstore", "msstore", "https://storeedgefd.dsx.mp.microsoft.com/v9.0") { IsPredefined = true, IsTrusted = true, Agreements = [new("Terms of Transaction", "", "https://aka.ms/microsoft-store-terms-of-transaction")] },
    ]);

    public Task<StoreDetails?> DetailsAsync(StorePackage package, CancellationToken token) => Task.FromResult<StoreDetails?>(new StoreDetails
    {
        Version = package.Available, Publisher = package.Publisher ?? "Mozilla", Description = "Beschreibung aus der Paketquelle.", License = "MPL-2.0", InstallerType = "Nullsoft",
        Homepage = "https://example.org/", Agreements = package.Id == "Mozilla.Firefox" ? [new("Lizenz", "Testbedingungen", "https://example.org/terms")] : [],
    });

    public async Task<JobResult> RunAsync(JobKind kind, StorePackage package, bool agreed, IProgress<JobProgress> progress, CancellationToken token)
    {
        Ran.Add($"{kind} {package.Id} {agreed}");
        progress.Report(new JobProgress(JobStep.Downloading, 0.4));
        await Gate.Task.WaitAsync(token);
        var index = _all.FindIndex(other => other.Id == package.Id);
        _all[index] = package with { Installed = kind == JobKind.Remove ? null : package.Available, HasUpdate = false };
        return new JobResult(JobStep.Done);
    }
}

public sealed class StoreTests
{
    [Fact]
    public async Task Missing_or_present_WinGet_is_handled()
    {
        var source = new WinGetSource(_ => false);
        try
        {
            Assert.NotEmpty(await source.SourcesAsync(TestContext.Current.CancellationToken));
        }
        catch (StoreUnavailableException)
        {
            Assert.Skip("WinGet ist hier nicht vorhanden");
        }
    }

    [Fact]
    public void Signatures_and_programs_are_read()
    {
        Assert.Equal(SignatureState.Unknown, Signatures.Check(@"C:\gibt es nicht.exe").State);
        Assert.Equal(SignatureState.Missing, Signatures.Check(Environment.ProcessPath!).State);
        Assert.Equal(Environment.ProcessPath, InstalledPrograms.FromIcon($"\"{Environment.ProcessPath}\",0"));
        Assert.Null(InstalledPrograms.FromIcon("notepad.exe"));
        Assert.Null(InstalledPrograms.FromIcon(null));
        Assert.Null(InstalledPrograms.Program(["{gibt-es-nicht}"], null));
    }

    [Fact]
    public async Task Programs_are_installed_only_after_confirmation()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                var packages = new MemoryPackages();
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: true, Dispatcher.CurrentDispatcher, values: new MemoryValues(), packages: packages);
                await shell.StartAsync(null);
                shell.Settings.Current.Appearance.Language = LanguageMode.German;
                shell.OpenTool(NovaTool.Store);
                var window = Application.Current.Windows.OfType<StoreWindow>().Single();
                Assert.True(await WpfHost.Until(() => window.Rows.Items.Count == 3 && shell.Store.Installed is not null), "Auswahl fehlt");
                StoreRow Row(string id) => window.Rows.Items.Cast<StoreRow>().Single(row => row.Package.Id == id);
                Assert.False(Row("Vivaldi.Vivaldi").CanCheck);
                Row("Mozilla.Firefox").IsChecked = true;
                Row("Brave.Brave").IsChecked = true;
                window.Rows.SelectedItem = Row("Mozilla.Firefox");
                await Task.Delay(300);
                InterfaceTests.Save("Store", window);

                Answer(accept: false);
                Click(window.Run);
                Assert.Empty(packages.Ran);
                Answer(accept: true);
                Click(window.Run);
                Assert.True(await WpfHost.Until(() => packages.Ran.Count == 1), "Auftrag nicht gestartet");
                await Task.Delay(300);
                Assert.Equal("Install Mozilla.Firefox True", packages.Ran[0]);
                Assert.Equal(JobStep.Downloading, shell.Store.Queue.Jobs[0].Step);
                Assert.Equal(JobStep.Waiting, shell.Store.Queue.Jobs[1].Step);
                InterfaceTests.Save("Store Aufträge", window);
                packages.Gate.SetResult();
                Assert.True(await WpfHost.Until(() => !shell.Store.Queue.IsBusy && Row("Brave.Brave").Package.Installed is not null), "Liste nicht aktualisiert");
                Assert.Equal("Install Brave.Brave False", packages.Ran[1]);

                window.ShowPage("installed");
                await Task.Delay(200);
                Assert.Equal(5, window.Rows.Items.Count);
                Assert.False(window.Rows.Items.Cast<StoreRow>().Single(row => row.Package.Source.Length == 0).CanCheck);
                window.Rows.SelectedItem = Row("7zip.7zip");
                await Task.Delay(300);
                InterfaceTests.Save("Store Installiert", window);
                window.Search.Text = "vival";
                Assert.Single(window.Rows.Items);

                window.ShowPage("updates");
                await Task.Delay(200);
                Row("Vivaldi.Vivaldi").IsChecked = true;
                InterfaceTests.Save("Store Aktualisierungen", window);
                Answer(accept: true);
                Click(window.Run);
                Assert.True(await WpfHost.Until(() => window.Rows.Items.Count == 0), "Aktualisierung fehlt noch in der Liste");
                Assert.Equal("Update Vivaldi.Vivaldi False", packages.Ran[2]);

                window.ShowPage("sources");
                await Task.Delay(200);
                InterfaceTests.Save("Store Quellen", window);
                var toggle = Assert.Single(window.FindVisualChildren<NovaSwitch>(), item => item.IsVisible);
                Assert.False(toggle.IsChecked);
                Answer(accept: false);
                Click(toggle, change: true);
                Assert.False(toggle.IsChecked);
                Answer(accept: true);
                Click(toggle, change: true);
                Assert.True(toggle.IsChecked);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    internal static void Click(ButtonBase button, bool change = false)
    {
        if (change && button is ToggleButton toggle)
            toggle.IsChecked = toggle.IsChecked != true;
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }

    // Beantwortet die nächste Rückfrage
    internal static void Answer(bool accept)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            if (Application.Current.Windows.OfType<NovaDialog>().FirstOrDefault(dialog => dialog.IsVisible) is not { } dialog)
                return;
            timer.Stop();
            InterfaceTests.Save($"Store Rückfrage {accept}", dialog);
            dialog.DialogResult = accept;
        };
        timer.Start();
    }
}
