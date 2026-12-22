using NovaOS.Core.Apps;
using NovaOS.Core.Search;
using NovaOS.Core.Windowing;

namespace NovaOS.UnitTests;

public sealed class FileSearchTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("nova-test").FullName;

    public FileSearchTests()
    {
        Write("Rechnung März.pdf");
        Write("Urlaub", "Rechnung Hotel.pdf");
        Write("Urlaub", "Strand.jpg");
        Write("Projekte", "Nova", "Notizen.txt");
        Write("Projekte", "Nova", "tief", "tiefer", "noch tiefer", "ganz unten", "Rechnung alt.txt");
        Write(".verborgen", "Rechnung geheim.txt");
        Write("node_modules", "rechnung.js");
        Directory.CreateDirectory(Path.Combine(_root, "Rechnungen 2026"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    private List<string> Names(string query, int limit = 6, int maxEntries = 50000, int maxDepth = 5) =>
        FileSearch.Scan(query, [_root], CancellationToken.None, limit, maxEntries, maxDepth).Select(hit => Path.GetFileName(hit.Path)).ToList();

    [Fact]
    public void Files_and_folders_are_found_by_name()
    {
        var hits = FileSearch.Scan("rechnung", [_root], CancellationToken.None);
        Assert.Equal(["Rechnung März.pdf", "Rechnungen 2026", "Rechnung Hotel.pdf"], hits.Select(hit => Path.GetFileName(hit.Path)));
        Assert.Equal([false, true, false], hits.Select(hit => hit.IsFolder));
        Assert.Equal(["Strand.jpg"], Names("strand"));
        Assert.Equal(["Notizen.txt"], Names("notizen.txt"));
        Assert.Equal(["Rechnung März.pdf"], Names("marz"));
        Assert.Empty(Names("gibtesnicht"));
        Assert.Empty(Names("   "));
    }

    [Fact]
    public void Hidden_and_tool_folders_are_left_out()
    {
        Assert.DoesNotContain("Rechnung geheim.txt", Names("rechnung", limit: 50));
        Assert.DoesNotContain("rechnung.js", Names("rechnung", limit: 50));
    }

    [Fact]
    public void Search_is_bounded_in_depth_amount_and_time()
    {
        Assert.DoesNotContain("Rechnung alt.txt", Names("rechnung", limit: 50, maxDepth: 3));
        Assert.Contains("Rechnung alt.txt", Names("rechnung", limit: 50, maxDepth: 8));
        Assert.Single(Names("rechnung", limit: 1));
        Assert.Empty(Names("notizen", maxEntries: 2));

        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Throws<OperationCanceledException>(() => FileSearch.Scan("rechnung", [_root], cancel.Token));
        Assert.Empty(FileSearch.Scan("rechnung", [Path.Combine(_root, "fehlt")], CancellationToken.None));
    }

    [Fact]
    public void Index_results_are_ranked_and_cleaned()
    {
        (string, bool)[] found =
        [
            (@"C:\Users\ich\AppData\Roaming\Rechnung.tmp", false), (@"C:\Users\ich\Desktop\Rechnung.lnk", false),
            (@"C:\Users\ich\Dokumente\Abrechnung.docx", false), (@"C:\Users\ich\Dokumente\Rechnung.docx", false),
            (@"C:\Users\ich\Dokumente\Rechnungen", true), (@"C:\Users\ich\Dokumente\Rechnung.docx", false),
        ];
        var hits = FileSearch.Rank("rechnung", found);
        Assert.Equal([@"C:\Users\ich\Dokumente\Rechnung.docx", @"C:\Users\ich\Dokumente\Rechnungen", @"C:\Users\ich\Dokumente\Abrechnung.docx"], hits.Select(hit => hit.Path));
        Assert.True(hits[1].IsFolder);
        Assert.Equal("Rechnung.docx", FileSearch.NameOf(hits[0].Path));
        Assert.Equal(@"C:\Users\ich\Dokumente", FileSearch.FolderOf(hits[0].Path));
        Assert.Equal("", FileSearch.FolderOf("Datei.txt"));
    }

    [Theory]
    [InlineData("rechnung", "\"rechnung*\"")]
    [InlineData("  Rechnung  März ", "\"Rechnung*\" AND \"März*\"")]
    [InlineData("bericht-2026.pdf", "\"bericht*\" AND \"2026*\" AND \"pdf*\"")]
    [InlineData("a' OR 1=1 --", "\"a*\" AND \"OR*\" AND \"1*\" AND \"1*\"")]
    [InlineData("\"*\") OR CONTAINS(*,'x", "\"OR*\" AND \"CONTAINS*\" AND \"x*\"")]
    public void Index_query_contains_only_letters_and_digits(string query, string condition)
    {
        var sql = IndexQuery.Build(query, [@"C:\Users\O'Neil"])!;
        Assert.Contains($"CONTAINS(System.FileName, '{condition}')", sql);
        Assert.Contains("SCOPE='file:C:/Users/O''Neil'", sql);
        Assert.StartsWith("SELECT TOP 40 System.ItemPathDisplay, System.ItemType FROM SystemIndex WHERE (SCOPE=", sql);
        Assert.Equal(4, sql.Count(c => c == '\'') - 2);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a")]
    [InlineData("'\"*%()[]")]
    public void Nothing_searchable_gives_no_query(string query) => Assert.Null(IndexQuery.Build(query, []));

    [Fact]
    public void Moved_folders_are_searched_too() => Assert.Contains(
        @"WHERE (SCOPE='file:C:/Users/ich' OR SCOPE='file:D:/Dokumente') AND CONTAINS",
        IndexQuery.Build("rechnung", [@"C:\Users\ich", @"D:\Dokumente"]));

    [Fact]
    public void Long_input_is_cut()
    {
        var words = IndexQuery.Words(string.Join(' ', Enumerable.Range(0, 20).Select(index => new string('x', 100) + index)));
        Assert.Equal(6, words.Count);
        Assert.All(words, word => Assert.Equal(40, word.Length));
    }

    [Fact]
    public void Open_windows_are_found_by_title()
    {
        WindowInfo[] windows = [new() { Handle = 7, Title = "Rechnung März.pdf – Reader" }, new() { Handle = 8, Title = "Posteingang" }];
        var results = SearchEngine.Search("rechnung", AppCatalog.Empty, windows: windows);
        var window = Assert.Single(results);
        Assert.Equal((SearchKind.Window, (nint)7, "Rechnung März.pdf – Reader"), (window.Kind, window.Window, window.Title));
        Assert.Empty(SearchEngine.Search("rechnung", AppCatalog.Empty));
        Assert.Empty(SearchEngine.Search("zzz", AppCatalog.Empty, windows: windows));
    }
}
