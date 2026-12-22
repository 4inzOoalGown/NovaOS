using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Desktop;
using NovaOS.Explorer;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

public sealed class ExplorerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string At(params string[] parts) => Path.Combine([_root, "Dateien", .. parts]);

    private async Task Use(Func<ExplorerWindow, NovaShell, Task> test)
    {
        Directory.CreateDirectory(At("Ziel"));
        File.WriteAllText(At("Notiz 2.txt"), "Zwei");
        File.WriteAllText(At("Notiz 10.txt"), "Zehn: Größe");
        File.WriteAllBytes(At("Daten.bin"), [1, 0, 2, 0]);
        await WpfHost.Run(async () =>
        {
            using var shell = new NovaShell(new NovaPaths(Path.Combine(_root, "nova")), safeMode: true, Dispatcher.CurrentDispatcher, values: new MemoryValues());
            shell.OpenTool(NovaTool.Explorer, At());
            var window = Application.Current.Windows.OfType<ExplorerWindow>().Single();
            try
            {
                await Names(window.Current!.Active, 4);
                await test(window, shell);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static async Task<string[]> Names(FolderPane pane, int count)
    {
        string[] Read() => pane.List.Items.Cast<FileRow>().Select(row => row.Name).ToArray();
        Assert.True(await WpfHost.Until(() => Read().Length == count && !pane.IsLoading), string.Join(", ", Read()));
        return Read();
    }

    [Fact]
    public Task Folders_are_shown_navigated_and_split() => Use(async (window, shell) =>
    {
        var pane = window.Current!.Active;
        Assert.Equal(["Ziel", "Daten.bin", "Notiz 2.txt", "Notiz 10.txt"], await Names(pane, 4));
        Assert.Equal("Dateien", window.Current.Title);

        pane.List.SelectedItem = pane.List.Items[3];
        Assert.True(await WpfHost.Until(() => window.Preview.Text == "Zehn: Größe"));
        Assert.Null(PreviewPanel.ReadText(At("Daten.bin")));

        shell.Settings.Current.Explorer.Split = true;
        await Names(window.Current.Right!, 4);
        InterfaceTests.Save("Explorer", window);
        shell.Settings.Current.Explorer.Tiles = true;
        await Task.Delay(400);
        InterfaceTests.Save("Explorer-Kacheln", window);
        (shell.Settings.Current.Explorer.Split, shell.Settings.Current.Explorer.Tiles) = (false, false);

        pane.Navigate(At("Ziel"));
        await Names(pane, 0);
        pane.Up();
        await Names(pane, 4);
        Assert.Equal("Ziel", Assert.Single(pane.Selection).Name);
        pane.Back();
        Assert.Equal(At("Ziel"), pane.Folder);
        pane.Navigate("");
        Assert.True(await WpfHost.Until(() => pane.List.Items.Count > 0 && !pane.IsLoading));
        InterfaceTests.Save("Explorer-Laufwerke", window);

        shell.Open(At("Ziel"));
        Assert.Equal(2, window.Tabs.Count);
        Assert.Equal("Ziel", window.Current.Title);
    });

    [Fact]
    public Task File_operations_can_be_undone() => Use(async (window, _) =>
    {
        var (pane, work) = (window.Current!.Active, window.Operations);
        await work.RenameAsync(At("Notiz 2.txt"), "Neu.txt");
        Assert.Contains("Neu.txt", await Names(pane, 4));
        await work.TransferAsync([At("Neu.txt"), At("Daten.bin")], At("Ziel"), move: true);
        await Names(pane, 2);
        Assert.True(File.Exists(At("Ziel", "Neu.txt")));
        await work.TransferAsync([At("Notiz 10.txt")], At("Ziel"), move: false);
        Assert.Equal(3, Directory.GetFiles(At("Ziel")).Length);

        await work.UndoAsync();
        Assert.Equal(2, Directory.GetFiles(At("Ziel")).Length);
        Assert.True(File.Exists(At("Notiz 10.txt")));
        await work.UndoAsync();
        Assert.Empty(Directory.GetFiles(At("Ziel")));
        await work.UndoAsync();
        Assert.Equal("Zwei", File.ReadAllText(At("Notiz 2.txt")));
        Assert.Null(work.Undo.Last);
        await Names(pane, 4);
    });

    [Fact]
    public Task New_folders_and_zip_files_appear_in_the_list() => Use(async (window, _) =>
    {
        var (pane, work) = (window.Current!.Active, window.Operations);
        Assert.NotNull(work.CreateFolder(At()));
        await Names(pane, 5);
        await work.PackAsync([At("Notiz 2.txt"), At("Ziel")], At());
        Assert.Contains("Dateien.zip", await Names(pane, 6));
        await work.UnpackAsync(At("Dateien.zip"), At());
        await Names(pane, 7);
        Assert.Equal("Zwei", File.ReadAllText(At("Dateien", "Notiz 2.txt")));

        File.WriteAllText(At("Von außen.txt"), "x");
        Assert.Contains("Von außen.txt", await Names(pane, 8));
        pane.List.SelectAll();
        Assert.Equal(8, pane.Selection.Count);
        Assert.False(pane.HandleKey(Key.F9, ModifierKeys.None));
    });
}
