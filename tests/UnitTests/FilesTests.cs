using System.Globalization;
using System.IO.Compression;
using NovaOS.Core.Files;

namespace NovaOS.UnitTests;

public sealed class FilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Write(string content, params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private static FileEntry E(string name, bool folder = false, long size = 0, int day = 1) => new("/" + name, name, folder, size, new DateTime(2026, 1, day));

    [Fact]
    public void Numbers_are_sorted_by_value()
    {
        string[] names = ["Bild 10.png", "bild 2.png", "Bild 1.png", "Bild.png", "Bild 02.png"];
        Array.Sort(names, NaturalOrder.Compare);
        Assert.Equal(["Bild 1.png", "bild 2.png", "Bild 10.png"], names.Where(name => name is not ("Bild.png" or "Bild 02.png")));
        Assert.True(NaturalOrder.Compare("a99999999999999999999", "a100000000000000000000") < 0);
        Assert.Equal(0, NaturalOrder.Compare("a1", "a1"));
        Assert.NotEqual(0, NaturalOrder.Compare("a1", "a01"));
    }

    [Fact]
    public void Folders_come_first_in_every_order()
    {
        FileEntry[] all = [E("b.txt", size: 5, day: 3), E("Z", folder: true), E("a.png", size: 9, day: 2), E("A", folder: true)];
        string Order(FileColumn column, bool descending, string filter = "") => string.Join(' ', FileList.Arrange(all, filter, column, descending).Select(entry => entry.Name));
        Assert.Equal("A Z a.png b.txt", Order(FileColumn.Name, false));
        Assert.Equal("Z A b.txt a.png", Order(FileColumn.Name, true));
        Assert.Equal("A Z a.png b.txt", Order(FileColumn.Size, true));
        Assert.Equal("A Z b.txt a.png", Order(FileColumn.Modified, true));
        Assert.Equal("a.png", Order(FileColumn.Name, false, "PNG"));
    }

    [Fact]
    public void Folder_content_is_read()
    {
        Write("abc", "Datei.TXT");
        Write("x", "Ordner", "tief.txt");
        var entries = FileList.Read(_root, hidden: false)!;
        Assert.Equal(2, entries.Count);
        Assert.Equal((".txt", 3L), entries.Where(entry => !entry.IsFolder).Select(entry => (entry.Extension, entry.Size)).Single());
        Assert.Null(FileList.Read(Path.Combine(_root, "fehlt"), hidden: false));
    }

    [Theory]
    [InlineData("Bericht.txt", true)]
    [InlineData(".gitignore", true)]
    [InlineData("a/b", false)]
    [InlineData("a:b", false)]
    [InlineData("con.txt", false)]
    [InlineData("name.", false)]
    [InlineData("name ", false)]
    [InlineData("", false)]
    public void File_names_are_checked(string name, bool valid) => Assert.Equal(valid, FileText.IsValidName(name));

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1536, "1,5 KB")]
    [InlineData(157286400, "150 MB")]
    public void Sizes_are_readable(long bytes, string text) => Assert.Equal(text, FileText.Size(bytes, CultureInfo.GetCultureInfo("de-DE")));

    [Fact]
    public void Free_names_are_numbered()
    {
        var taken = new HashSet<string> { Path.Combine("o", "a.txt"), Path.Combine("o", "a (2).txt") };
        Assert.Equal(Path.Combine("o", "a (3).txt"), FileText.FreePath("o", "a.txt", taken.Contains));
        Assert.Equal(Path.Combine("o", "b"), FileText.FreePath("o", "b", taken.Contains));
    }

    [Fact]
    public void Path_is_split_into_its_parts()
    {
        var crumbs = FileText.Crumbs(Path.Combine(_root, "eins", "zwei"));
        Assert.Equal(["eins", "zwei"], crumbs.TakeLast(2).Select(crumb => crumb.Name));
        Assert.Equal(_root, crumbs[^3].Path);
    }

    [Fact]
    public void Every_windows_page_has_its_place()
    {
        var grouped = NovaOS.Core.Search.SettingsIndex.Groups.SelectMany(group => group.Names).Select(NovaOS.Core.Search.SettingsIndex.Link).ToList();
        Assert.Equal(NovaOS.Core.Search.SettingsIndex.Links.Where(link => link.Target.StartsWith("ms-settings:")).Select(link => link.Target).Order(), grouped.Select(link => link.Target).Order());
    }

    [Fact]
    public void History_forgets_the_way_forward_after_a_new_step()
    {
        var history = new FolderHistory();
        foreach (var path in new[] { "a", "b", "B", "c" })
            history.Add(path);
        Assert.Equal("b", history.Back());
        Assert.Equal("a", history.Back());
        Assert.Null(history.Back());
        Assert.Equal("b", history.Forward());
        history.Add("d");
        Assert.False(history.CanGoForward);
        Assert.Equal("b", history.Back());
    }

    [Fact]
    public void Undo_keeps_only_what_was_really_created()
    {
        var undo = new FileUndo();
        undo.Add(new FileStep(FileAction.Move, []));
        Assert.Null(undo.Last);
        for (var index = 0; index < 60; index++)
            undo.Add(new FileStep(FileAction.Rename, [("a", index.ToString())]));
        var count = 0;
        while (undo.Take() is not null)
            count++;
        Assert.Equal(50, count);
        Assert.Equal([("a", "x")], FileUndo.Created([("a", "x"), ("b", "y"), ("c", "z")], new HashSet<string> { "y" }, path => path != "z"));
    }

    [Fact]
    public void Zip_survives_the_round_trip()
    {
        var file = Write("Größe", "Ä.txt");
        Write("tief", "Ordner", "unter", "b.txt");
        Directory.CreateDirectory(Path.Combine(_root, "Ordner", "leer"));
        var progress = new List<double>();
        var zip = ZipTool.Pack([file, Path.Combine(_root, "Ordner")], _root, "Paket.zip", new Collect(progress), CancellationToken.None);
        Assert.Equal(1, progress[^1]);
        Assert.EndsWith("Paket (2).zip", ZipTool.Pack([file], _root, "Paket.zip", null, CancellationToken.None));
        var target = ZipTool.Unpack(zip, _root, null, CancellationToken.None);
        Assert.Equal("Größe", File.ReadAllText(Path.Combine(target, "Ä.txt")));
        Assert.Equal("tief", File.ReadAllText(Path.Combine(target, "Ordner", "unter", "b.txt")));
        Assert.True(Directory.Exists(Path.Combine(target, "Ordner", "leer")));
        Assert.EndsWith("Paket (2)", ZipTool.Unpack(zip, _root, null, CancellationToken.None));
    }

    [Theory]
    [InlineData("../boese.txt")]
    [InlineData("a/../../boese.txt")]
    [InlineData("..\\boese.txt")]
    [InlineData("/boese.txt")]
    [InlineData("a.txt:strom")]
    public void Zip_cannot_write_outside_its_folder(string name)
    {
        var path = Path.Combine(_root, "Falle.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry(name).Open()))
                writer.Write("x");
        Assert.Throws<InvalidDataException>(() => ZipTool.Unpack(path, _root, null, CancellationToken.None));
        Assert.Equal([path], Directory.GetFileSystemEntries(_root));
    }

    [Fact]
    public void Folder_links_are_not_followed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Verknüpfungen brauchen dort besondere Rechte");
        Write("x", "Ordner", "a.txt");
        Directory.CreateSymbolicLink(Path.Combine(_root, "Ordner", "kreis"), _root);
        using var zip = ZipFile.OpenRead(ZipTool.Pack([Path.Combine(_root, "Ordner")], _root, "b.zip", null, CancellationToken.None));
        Assert.Equal(["Ordner/", "Ordner/a.txt", "Ordner/kreis/"], zip.Entries.Select(entry => entry.FullName).Order());
    }

    [Fact]
    public void Cancelled_zip_leaves_nothing_behind()
    {
        var file = Write("x", "a.txt");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Throws<OperationCanceledException>(() => ZipTool.Pack([file], _root, "b.zip", null, cancel.Token));
        Assert.Equal([file], Directory.GetFileSystemEntries(_root));
    }

    private sealed class Collect(List<double> values) : IProgress<double>
    {
        public void Report(double value) => values.Add(value);
    }
}
