using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.Win32;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Cleaning;
using NovaOS.Desktop;
using NovaOS.Native.Changes;
using NovaOS.Settings;
using NovaOS.Settings.Pages;
using NovaOS.UI.Controls;

namespace NovaOS.IntegrationTests;

// Ersatz für die Registry, damit Tests keine Einstellungen ändern
internal sealed class MemoryValues : IValueStore
{
    public Dictionary<(string, string), StoredValue> Values { get; } = [];

    public StoredValue? Read(string key, string name) => Values.GetValueOrDefault((key, name));
    public void Write(string key, string name, StoredValue value) => Values[(key, name)] = value;
    public void Delete(string key, string name) => Values.Remove((key, name));
}

public sealed class ChangesTests
{
    [Fact]
    public void Registry_values_come_back_exactly()
    {
        var key = $@"Software\NovaOS-Test-{Guid.NewGuid():N}";
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            using (var opened = Registry.CurrentUser.CreateSubKey(key))
            {
                opened.SetValue("dword", unchecked((int)0xFFFFFFFE), RegistryValueKind.DWord);
                opened.SetValue("qword", long.MinValue, RegistryValueKind.QWord);
                opened.SetValue("text", "a \"b\"", RegistryValueKind.String);
                opened.SetValue("expand", @"%TEMP%\x", RegistryValueKind.ExpandString);
                opened.SetValue("binary", new byte[] { 0, 1, 255 }, RegistryValueKind.Binary);
                opened.SetValue("multi", new[] { "eins", "zwei" }, RegistryValueKind.MultiString);
            }
            var store = new WindowsValues();
            string[] names = ["dword", "qword", "text", "expand", "binary", "multi", "neu"];
            var before = names.Select(name => store.Read(key, name)).ToList();
            Assert.Equal(@"%TEMP%\x", before[3]!.Data);
            Assert.Null(before[6]);

            var changes = new WindowsChanges(store, Path.Combine(folder, "changes.json"));
            foreach (var name in names)
                changes.Set(key, name, StoredValue.Number(1));
            Assert.All(names, name => Assert.Equal(StoredValue.Number(1), store.Read(key, name)));
            Assert.Equal((7, 0), new WindowsChanges(store, Path.Combine(folder, "changes.json")).RestoreAll());
            Assert.Equal(before, names.Select(name => store.Read(key, name)));
            using var after = Registry.CurrentUser.OpenSubKey(key)!;
            Assert.Equal(unchecked((int)0xFFFFFFFE), after.GetValue("dword"));
            Assert.Equal(new byte[] { 0, 1, 255 }, after.GetValue("binary"));
            Assert.Equal(new[] { "eins", "zwei" }, after.GetValue("multi"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Power_settings_are_read()
    {
        Assert.SkipWhen(PowerPlans.Current() is null, "Keine Energiesparpläne vorhanden");
        var plan = PowerPlans.Current()!.Value;
        Assert.Contains(PowerPlans.List(), item => item.Id == plan && item.Name.Length > 0);
        Assert.NotNull(new WindowsValues().Read(PowerPlans.Key + plan, "display-ac"));
    }

    [Fact]
    public void Clean_areas_are_safe()
    {
        Assert.NotEmpty(CleanAreas.Personal);
        Assert.All(CleanAreas.All, area => Assert.All(area.Roots, root => Assert.True(Cleaner.IsSafe(root, CleanAreas.Personal), root)));
        Assert.All(CleanAreas.All, area => Assert.True(area.MinAge >= TimeSpan.FromHours(24)));
        Assert.False(Cleaner.IsSafe(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), CleanAreas.Personal));
        Assert.False(Cleaner.IsSafe(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), CleanAreas.Personal));
    }

    [Fact]
    public async Task Privacy_switches_change_and_restore_values()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        try
        {
            await WpfHost.Run(async () =>
            {
                var values = new MemoryValues();
                var advertising = Privacy.Items[0].Values[0];
                values.Write(advertising.Key, advertising.Name, StoredValue.Number(1));
                using var shell = new NovaShell(new NovaPaths(folder), safeMode: true, Dispatcher.CurrentDispatcher, values: values);
                await shell.StartAsync(null);
                shell.OpenSettings("privacy");
                await Settle();
                var window = Application.Current.Windows.OfType<SettingsWindow>().Single();
                var page = window.FindVisualChildren<PrivacyPage>().Single();
                var switches = page.FindVisualChildren<NovaSwitch>().ToList();
                Assert.Equal(Privacy.Items.Count, switches.Count);
                Assert.Single(values.Values);
                switches[0].IsChecked = true;
                Assert.Equal(StoredValue.Number(0), values.Read(advertising.Key, advertising.Name));
                InterfaceTests.Save("Datenschutz", window);

                shell.OpenSettings("backup");
                await Settle();
                var backup = window.FindVisualChildren<BackupPage>().Single();
                var undo = backup.FindVisualChildren<Button>().Single(button => button.Name == "ChangesButton");
                Assert.True(undo.IsEnabled);
                Assert.Equal((1, 0), shell.System.Changes.RestoreAll());
                Assert.Equal(StoredValue.Number(1), Assert.Single(values.Values).Value);

                shell.OpenSettings("clean");
                await Settle();
                var clean = window.FindVisualChildren<CleanPage>().Single();
                Assert.False(clean.FindVisualChildren<Button>().Single(button => button.Name == "DeleteButton").IsEnabled);
                clean.FindVisualChildren<Button>().Single(button => button.Name == "ScanButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.True(await WpfHost.Until(() => clean.FindVisualChildren<Button>().Single(button => button.Name == "ScanButton").IsEnabled));
                Assert.All(clean.FindVisualChildren<SettingRow>().Take(5), row => Assert.Contains("·", row.Title));
                InterfaceTests.Save("Aufräumen", window);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task Settle()
    {
        await Task.Delay(300);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }
}
