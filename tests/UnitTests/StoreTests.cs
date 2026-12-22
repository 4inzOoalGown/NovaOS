using NovaOS.Core.Store;

namespace NovaOS.UnitTests;

public sealed class StoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static readonly StorePackage New = new("Mozilla.Firefox", "Mozilla Firefox", "winget") { Available = "2" };
    private static readonly StorePackage Old = New with { Installed = "1", HasUpdate = true };

    private sealed class FakeSource : IPackageSource
    {
        public List<string> Ran { get; } = [];
        public Func<StorePackage, IProgress<JobProgress>, CancellationToken, Task<JobResult>> Work { get; set; } = (_, _, _) => Task.FromResult(new JobResult(JobStep.Done));

        public Task<StoreResult> SearchAsync(string text, CancellationToken token) => throw new NotSupportedException();
        public Task<StoreResult> FindAsync(IReadOnlyList<string> ids, CancellationToken token) => throw new NotSupportedException();
        public Task<StoreResult> InstalledAsync(CancellationToken token) => throw new NotSupportedException();
        public Task<StoreDetails?> DetailsAsync(StorePackage package, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<StoreSource>> SourcesAsync(CancellationToken token) => throw new NotSupportedException();

        public Task<JobResult> RunAsync(JobKind kind, StorePackage package, bool agreed, IProgress<JobProgress> progress, CancellationToken token)
        {
            Ran.Add($"{kind} {package.Id} {agreed}");
            return Work(package, progress, token);
        }
    }

    [Theory]
    [InlineData(@"MSIX\Microsoft.VCLibs.140.00_14.0_x64__8wekyb3d8bbwe", true)]
    [InlineData("Microsoft.DesktopAppInstaller", true)]
    [InlineData(@"ARP\Machine\X86\Microsoft Edge", true)]
    [InlineData("Microsoft.EdgeWebView2Runtime", true)]
    [InlineData("Microsoft.VisualStudioCode", false)]
    [InlineData(@"MSIX\Microsoft.Windows.Photos_1_x64__8wekyb3d8bbwe", false)]
    [InlineData("Microsoft.WindowsTerminal", false)]
    [InlineData("Mozilla.Firefox", false)]
    public void Parts_of_Windows_cannot_be_removed(string id, bool expected)
    {
        Assert.Equal(expected, StoreRules.IsProtected(id));
        Assert.Equal(!expected, StoreRules.CanRemove(new StorePackage(id, id, "") { Installed = "1" }));
    }

    [Fact]
    public void Only_fitting_actions_are_allowed()
    {
        Assert.True(StoreRules.CanInstall(New));
        Assert.False(StoreRules.CanUpdate(New));
        Assert.False(StoreRules.CanRemove(New));
        Assert.False(StoreRules.CanInstall(Old));
        Assert.True(StoreRules.CanUpdate(Old));
        Assert.False(StoreRules.CanInstall(New with { Source = "" }));
    }

    [Theory]
    [InlineData("https://example.org/a", "https://example.org/a")]
    [InlineData("file:///C:/Windows/notepad.exe", null)]
    [InlineData("ms-settings:apps", null)]
    [InlineData("example.org", null)]
    [InlineData(null, null)]
    public void Only_web_links_are_opened(string? address, string? expected) => Assert.Equal(expected, StoreRules.Link(address));

    [Fact]
    public void Filter_needs_every_word()
    {
        StorePackage[] list = [New with { Publisher = "Mozilla" }, new("7zip.7zip", "7-Zip", "winget")];
        Assert.Equal("Mozilla Firefox", Assert.Single(StoreRules.Filter(list, "fire mozi")).Name);
        Assert.Equal(2, StoreRules.Filter(list, " ").Count());
        Assert.Empty(StoreRules.Filter(list, "fire zip"));
    }

    [Fact]
    public void Collections_have_no_duplicates()
    {
        var ids = StoreCollections.All.SelectMany(collection => collection.Ids).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Agreements_count_only_for_the_accepted_wording()
    {
        var path = Path.Combine(_folder, "store.json");
        var source = new StoreSource("store", "msstore", "https://example.org") { Agreements = [new("Bedingungen", "Fassung 1", "")] };
        var data = new StoreData(path);
        Assert.False(data.HasAccepted(source));
        Assert.True(data.HasAccepted(source with { Agreements = [] }));
        Assert.False(data.HasAccepted(source with { Agreements = [], IsKnown = false }));
        data.SetAccepted(source, true);
        data.SetFavorite("Mozilla.Firefox", true);
        data.SetFavorite("mozilla.firefox", true);

        var again = new StoreData(path);
        Assert.True(again.HasAccepted(source));
        Assert.False(again.HasAccepted(source with { Agreements = [new("Bedingungen", "Fassung 2", "")] }));
        Assert.Single(again.Favorites);
        Assert.True(again.IsFavorite("MOZILLA.FIREFOX"));
        again.SetAccepted(source, false);
        Assert.False(new StoreData(path).HasAccepted(source));
    }

    [Fact]
    public void Broken_files_are_ignored()
    {
        var path = Path.Combine(_folder, "store.json");
        File.WriteAllText(path, "{ kaputt");
        Assert.Empty(new StoreData(path).Favorites);
    }

    [Fact]
    public async Task Jobs_run_one_after_another()
    {
        var first = new TaskCompletionSource<JobResult>();
        var source = new FakeSource { Work = (package, _, _) => package == New ? first.Task : Task.FromResult(new JobResult(JobStep.Failed, JobFailure.Hash, 7)) };
        var queue = new StoreQueue(source);
        var other = new StorePackage("7zip.7zip", "7-Zip", "winget");
        var one = queue.Add(JobKind.Install, New, agreed: true)!;
        var two = queue.Add(JobKind.Install, other)!;
        Assert.Null(queue.Add(JobKind.Install, New));
        Assert.Null(queue.Add(JobKind.Remove, New));
        Assert.Equal(["Install Mozilla.Firefox True"], source.Ran);
        Assert.True(queue.IsBusy);

        var emptied = new TaskCompletionSource();
        queue.Emptied += emptied.SetResult;
        first.SetResult(new JobResult(JobStep.Restart));
        await emptied.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(JobStep.Restart, one.Step);
        Assert.Equal((JobStep.Failed, JobFailure.Hash), (two.Step, two.Result.Failure));
        Assert.Equal(["Install Mozilla.Firefox True", "Install 7zip.7zip False"], source.Ran);
        queue.ClearFinished();
        Assert.Empty(queue.Jobs);
    }

    [Fact]
    public async Task Waiting_jobs_are_cancelled_without_starting()
    {
        var source = new FakeSource
        {
            Work = async (_, _, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return default;
            },
        };
        var queue = new StoreQueue(source);
        var emptied = new TaskCompletionSource();
        queue.Emptied += emptied.SetResult;
        var one = queue.Add(JobKind.Install, New)!;
        var two = queue.Add(JobKind.Install, new StorePackage("7zip.7zip", "7-Zip", "winget"))!;
        queue.CancelAll();
        await emptied.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal((JobStep.Cancelled, JobStep.Cancelled), (one.Step, two.Step));
        Assert.Single(source.Ran);
    }

    [Fact]
    public async Task Errors_do_not_stop_the_queue()
    {
        var source = new FakeSource { Work = (package, _, _) => package == New ? throw new StoreUnavailableException("fehlt") : Task.FromResult(new JobResult(JobStep.Done)) };
        var queue = new StoreQueue(source);
        var results = new List<JobFailure>();
        queue.Finished += job => results.Add(job.Result.Failure);
        queue.Add(JobKind.Install, New);
        queue.Add(JobKind.Update, Old with { Id = "x" });
        await Task.Yield();
        Assert.Equal([JobFailure.Unavailable, JobFailure.None], results);
    }
}
