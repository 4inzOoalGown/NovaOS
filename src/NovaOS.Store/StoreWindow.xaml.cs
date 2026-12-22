using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Store;
using NovaOS.Native.Store;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Store;

public partial class StoreWindow
{
    private const string Discover = "discover", Installed = "installed", Updates = "updates", SourcesId = "sources", Favorites = "favorites";
    private const string WinGetPage = "ms-windows-store://pdp/?productid=9NBLGGH4NNS1";
    private const int MinimumLetters = 2, AgreementLength = 1200;
    private static readonly (string Id, string Icon)[] Pages = [(Discover, "store"), (Installed, "apps"), (Updates, "download"), (SourcesId, "globe")];

    private readonly INovaShell _shell;
    private readonly DispatcherTimer _typing = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Dictionary<string, StorePackage> _checked = [];
    private readonly Dictionary<string, StoreDetails?> _details = [];
    private CancellationTokenSource _search = new(), _reading = new();
    private StoreResult? _found;
    private string _page = Discover, _category = StoreCollections.All[0].Name;
    private bool _isSearching, _isMissing, _isPreparing, _closed;

    public StoreWindow(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        foreach (var (id, icon) in Pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new NovaIcon { Kind = icon, Margin = new(0, 0, 14, 0) });
            row.Children.Add(new TextBlock { Text = Texts.Get($"store.{id}"), VerticalAlignment = VerticalAlignment.Center });
            var item = new ListBoxItem { Content = row, Tag = id };
            AutomationProperties.SetName(item, Texts.Get($"store.{id}"));
            Navigation.Items.Add(item);
        }
        foreach (var name in StoreCollections.All.Select(collection => collection.Name).Prepend(Favorites))
        {
            var choice = new RadioButton { Content = Texts.Get($"store.category.{name}"), GroupName = "Category", IsChecked = name == _category };
            choice.SetResourceReference(StyleProperty, "Nova.Segment");
            choice.Click += (_, _) =>
            {
                _category = name;
                if (Search.Text.Length > 0)
                    Search.Text = "";
                else
                    _ = FindAsync();
            };
            Categories.Children.Add(choice);
        }
        _typing.Tick += (_, _) =>
        {
            _typing.Stop();
            _ = FindAsync();
        };
        foreach (var job in Store.Queue.Jobs)
            Jobs.Items.Add(new JobRow(job));
        Store.Queue.Jobs.CollectionChanged += OnJobs;
        Store.Changed += OnInstalled;
        Closed += (_, _) =>
        {
            _closed = true;
            _typing.Stop();
            _search.Cancel();
            _reading.Cancel();
            Store.Queue.Jobs.CollectionChanged -= OnJobs;
            Store.Changed -= OnInstalled;
        };
        ShowJobs();
        ShowPage(null);
        _ = Store.RefreshAsync();
    }

    private StoreService Store => _shell.Store;

    public void ShowPage(string? id)
    {
        var index = Array.FindIndex(Pages, page => page.Id == id);
        if (index >= 0 || Navigation.SelectedIndex < 0)
            Navigation.SelectedIndex = Math.Max(0, index);
    }

    private void OnPage(object sender, SelectionChangedEventArgs e)
    {
        _page = (Navigation.SelectedItem as ListBoxItem)?.Tag as string ?? Discover;
        _checked.Clear();
        ListPage.Visibility = _page == SourcesId ? Visibility.Collapsed : Visibility.Visible;
        SourcesPage.Visibility = _page == SourcesId ? Visibility.Visible : Visibility.Collapsed;
        CategoryFrame.Visibility = _page == Discover ? Visibility.Visible : Visibility.Collapsed;
        Reload.Visibility = _page == Discover ? Visibility.Collapsed : Visibility.Visible;
        if (Search.Text.Length > 0)
            Search.Text = "";
        else if (_page == Discover)
            _ = FindAsync();
        if (_page == SourcesId)
            _ = ShowSourcesAsync();
        else
            ShowRows();
    }

    // Suchen
    private void OnSearch(object sender, TextChangedEventArgs e)
    {
        _typing.Stop();
        if (_page == Discover)
            _typing.Start();
        else
            ShowRows();
    }

    private async Task FindAsync()
    {
        _search.Cancel();
        var current = _search = new CancellationTokenSource();
        var text = Search.Text.Trim();
        _isSearching = true;
        _found = null;
        ShowRows();
        try
        {
            var ids = _category == Favorites ? Store.Data.Favorites : StoreCollections.All.First(collection => collection.Name == _category).Ids;
            var found = text.Length >= MinimumLetters ? await Store.Source.SearchAsync(text, current.Token) : await Store.Source.FindAsync(ids, current.Token);
            if (current.IsCancellationRequested)
                return;
            if (text.Length < MinimumLetters && _category != Favorites)
                found = found with { Packages = found.Packages.Where(package => package.Source == StoreCollections.Source).ToList() };
            (_found, _isMissing) = (found, false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception error)
        {
            if (current.IsCancellationRequested)
                return;
            Log.Error("Programmsuche fehlgeschlagen", error);
            _isMissing = true;
        }
        _isSearching = false;
        ShowRows();
    }

    private void OnInstalled()
    {
        _details.Clear();
        if (_page == Discover && Store.Installed is not null && _found is { } found)
        {
            var known = Store.Installed.Packages.GroupBy(package => package.Key).ToDictionary(group => group.Key, group => group.First());
            _found = found with { Packages = found.Packages.Select(package => known.GetValueOrDefault(package.Key) ?? package with { Installed = null, HasUpdate = false }).ToList() };
        }
        foreach (var (key, package) in _checked.ToList())
            if (Find(key) is not { } now || !StoreRules.Can(Kind, now))
                _checked.Remove(key);
        if (_page != SourcesId)
            ShowRows();
    }

    private void OnReload(object sender, RoutedEventArgs e)
    {
        _ = Store.RefreshAsync();
        ShowRows();
    }

    private void OnGetWinGet(object sender, RoutedEventArgs e) => _shell.Open(WinGetPage);

    // Liste
    private JobKind Kind => _page switch { Installed => JobKind.Remove, Updates => JobKind.Update, _ => JobKind.Install };

    private IEnumerable<StorePackage> Packages => _page switch
    {
        Installed => (Store.Installed?.Packages ?? []).OrderBy(package => package.Name, StringComparer.CurrentCultureIgnoreCase),
        Updates => (Store.Installed?.Packages ?? []).Where(package => package.HasUpdate).OrderBy(package => package.Name, StringComparer.CurrentCultureIgnoreCase),
        _ => _found?.Packages ?? [],
    };

    private StorePackage? Find(string key) => Packages.FirstOrDefault(package => package.Key == key);

    private void ShowRows()
    {
        var selected = (Rows.SelectedItem as StoreRow)?.Package.Key;
        var packages = (_page == Discover ? Packages : StoreRules.Filter(Packages, Search.Text)).ToList();
        var rows = packages.Select(package => new StoreRow(package, StoreRules.Can(Kind, package), _checked.ContainsKey(package.Key), Store.Data.IsFavorite(package.Id), OnChecked)).ToList();
        Rows.ItemsSource = rows;
        Rows.SelectedItem = rows.FirstOrDefault(row => row.Package.Key == selected);

        var isLoading = _page == Discover ? _isSearching : Store.Installed is null && !Store.IsMissing;
        var isMissing = !isLoading && (_page == Discover ? _isMissing : Store.IsMissing);
        Rows.Visibility = rows.Count > 0 && !isMissing ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = Rows.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        EmptyTitle.Text = Texts.Get(isLoading ? "store.loading" : isMissing ? "store.missing" : _page == Updates && Search.Text.Length == 0 ? "store.uptodate" : _page == Discover && _category == Favorites && Search.Text.Length == 0 ? "store.nofavorites" : "store.nothing");
        EmptyInfo.Text = isMissing ? Texts.Get(Environment.IsPrivilegedProcess ? "store.missing.admin" : "store.missing.info") : "";
        GetWinGet.Visibility = isMissing ? Visibility.Visible : Visibility.Collapsed;

        var result = _page == Discover ? _found : Store.Installed;
        List<string> notices = [];
        if (_page == Discover && Search.Text.Trim().Length < MinimumLetters && _category != Favorites)
            notices.Add(Texts.Get("store.selection"));
        if (result?.IsLimited == true)
            notices.Add(Texts.Get("store.limited"));
        if (result?.Unreachable.Count > 0)
            notices.Add(Texts.Format("store.unreachable", string.Join(", ", result.Unreachable)));
        Notice.Text = string.Join("  ", notices);
        Notice.Visibility = notices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowActions();
        _ = ShowDetailsAsync();
    }

    private void OnChecked(StoreRow row)
    {
        if (row.IsChecked)
            _checked[row.Package.Key] = row.Package;
        else
            _checked.Remove(row.Package.Key);
        ShowActions();
    }

    private void ShowActions()
    {
        var possible = (Rows.ItemsSource as IEnumerable<StoreRow> ?? []).Where(row => row.CanCheck).ToList();
        Actions.Visibility = Rows.Visibility == Visibility.Visible && (possible.Count > 0 || _checked.Count > 0) ? Visibility.Visible : Visibility.Collapsed;
        CheckAll.Visibility = _page == Updates ? Visibility.Visible : Visibility.Collapsed;
        CheckAll.Content = Texts.Get(possible.All(row => row.IsChecked) ? "store.uncheckall" : "store.checkall");
        Count.Text = Texts.Format("store.count", _checked.Count);
        Run.Content = Texts.Get(_isPreparing ? "store.preparing" : $"store.run.{Kind.ToString().ToLowerInvariant()}");
        Run.IsEnabled = _checked.Count > 0 && !_isPreparing;
    }

    private void OnCheckAll(object sender, RoutedEventArgs e)
    {
        var possible = (Rows.ItemsSource as IEnumerable<StoreRow> ?? []).Where(row => row.CanCheck).ToList();
        var on = possible.Any(row => !row.IsChecked);
        foreach (var row in possible)
            row.IsChecked = on;
    }

    private void OnRun(object sender, RoutedEventArgs e) => _ = StartAsync(Kind, [.. _checked.Values]);

    // Bestätigen und einreihen
    private async Task StartAsync(JobKind kind, List<StorePackage> packages)
    {
        if (_isPreparing || packages.Count == 0)
            return;
        var agreements = new Dictionary<string, IReadOnlyList<StoreAgreement>>();
        if (kind != JobKind.Remove)
        {
            _isPreparing = true;
            ShowActions();
            foreach (var package in packages)
                if (await ReadAsync(package, CancellationToken.None) is { Agreements.Count: > 0 } details)
                    agreements[package.Key] = details.Agreements;
            _isPreparing = false;
            if (_closed)
                return;
            ShowActions();
        }
        var name = kind.ToString().ToLowerInvariant();
        var lines = packages.Select(package => kind switch
        {
            JobKind.Remove => $"• {package.Name}",
            JobKind.Update => $"• {package.Name}: {StoreTexts.Status(package)}",
            _ => $"• {package.Name} {package.Available} ({package.Source})",
        });
        List<string> message = [string.Join("\n", lines), Texts.Get($"store.confirm.{name}")];
        foreach (var package in packages.Where(package => agreements.ContainsKey(package.Key)))
            message.Add($"{Texts.Format("store.agreements", package.Name)}\n{Describe(agreements[package.Key])}");
        if (!NovaDialog.Confirm(Texts.Get($"store.run.{name}"), string.Join("\n\n", message), Texts.Get($"store.accept.{name}")))
            return;
        foreach (var package in packages)
        {
            Store.Queue.Add(kind, package, agreed: agreements.ContainsKey(package.Key));
            _checked.Remove(package.Key);
        }
        if (!_closed)
            ShowRows();
    }

    private static string Describe(IEnumerable<StoreAgreement> agreements) => string.Join("\n", agreements.Select(item =>
    {
        var text = item.Text.Length > AgreementLength ? item.Text[..AgreementLength] + " …" : item.Text;
        return string.Join("\n", new[] { item.Label, text, item.Url }.Where(part => part.Length > 0));
    }));

    // Einzelheiten
    private void OnSelect(object sender, SelectionChangedEventArgs e) => _ = ShowDetailsAsync();

    private async Task<StoreDetails?> ReadAsync(StorePackage package, CancellationToken token)
    {
        if (_details.TryGetValue(package.Key, out var known))
            return known;
        try
        {
            return _details[package.Key] = await Store.Source.DetailsAsync(package, token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception error)
        {
            Log.Error($"Angaben zu {package.Id} nicht gelesen", error);
            return null;
        }
    }

    private async Task ShowDetailsAsync()
    {
        _reading.Cancel();
        var current = _reading = new CancellationTokenSource();
        var package = (Rows.SelectedItem as StoreRow)?.Package;
        Details.Visibility = package is null ? Visibility.Collapsed : Visibility.Visible;
        if (package is null)
            return;
        ShowDetails(package, null, null, isLoading: true);
        var details = await ReadAsync(package, current.Token);
        if (current.IsCancellationRequested)
            return;
        Signature? signature = details?.Program is { } program ? await Task.Run(() => Signatures.Check(program)) : null;
        if (!current.IsCancellationRequested)
            ShowDetails(package, details, signature, isLoading: false);
    }

    private void ShowDetails(StorePackage package, StoreDetails? details, Signature? signature, bool isLoading)
    {
        DetailsBody.Children.Clear();
        AddText(package.Name, "Nova.Subtitle", new(0));
        AddText(package.Id, "Nova.Caption", new(0, 2, 0, 14));
        foreach (var kind in Enum.GetValues<JobKind>().Where(kind => StoreRules.Can(kind, package)))
        {
            var button = AddButton(Texts.Get($"store.accept.{kind.ToString().ToLowerInvariant()}"), () => _ = StartAsync(kind, [package]), kind == JobKind.Remove ? "Nova.Button" : "Nova.AccentButton");
            button.IsEnabled = !_isPreparing && (kind != JobKind.Install || details?.IsApplicable != false);
        }
        if (package.Source.Length > 0)
        {
            var favorite = Store.Data.IsFavorite(package.Id);
            AddButton(Texts.Get(favorite ? "gaming.unfavorite" : "gaming.favorite"), () =>
            {
                if (_shell.System.Try(() => Store.Data.SetFavorite(package.Id, !favorite)))
                    ShowRows();
            });
        }
        if (package.Installed is not null && StoreRules.IsProtected(package.Id))
            AddText(Texts.Get("store.protected"), "Nova.Caption", new(0, 4, 0, 0));

        if (details?.Description is { } description)
            AddText(description, "Nova.Body", new(0, 12, 0, 4)).FontSize = 13;
        if (isLoading)
            AddText(Texts.Get("store.loading"), "Nova.Caption", new(0, 12, 0, 0));
        if (details is { IsApplicable: false })
            AddText(Texts.Get("store.failed.noinstaller"), "Nova.Caption", new(0, 8, 0, 0));

        AddText(Texts.Get("store.facts"), "Nova.Subtitle", new(0, 16, 0, 4));
        AddFact("store.fact.publisher", details?.Publisher ?? package.Publisher);
        AddFact("store.fact.installed", package.Installed is null ? null : StoreTexts.Version(package.Installed));
        AddFact("store.fact.available", details?.Version ?? package.Available);
        AddFact("store.fact.source", package.Source.Length > 0 ? package.Source : isLoading ? null : Texts.Get("store.source.none"));
        AddFact("store.fact.installer", details?.InstallerType);
        AddFact("store.fact.license", details?.License);
        AddFact("store.fact.admin", details?.NeedsAdministrator == true ? Texts.Get("store.fact.admin.yes") : null);

        if (package.Installed is not null && !isLoading)
        {
            AddText(Texts.Get("store.signature"), "Nova.Subtitle", new(0, 16, 0, 4));
            var state = signature?.State ?? SignatureState.Unknown;
            AddText(signature is { State: SignatureState.Valid, Signer: { } signer } ? Texts.Format("store.signature.valid.by", signer) : Texts.Get($"store.signature.{state.ToString().ToLowerInvariant()}"), "Nova.Body", new(0)).FontSize = 13;
            if (signature is not null && details?.Program is { } program)
                AddText(Path.GetFileName(program), "Nova.Caption", new(0, 2, 0, 0));
        }
        else if (!isLoading && details is not null)
            AddText(Texts.Get("store.checked"), "Nova.Caption", new(0, 14, 0, 0));

        List<(string Key, string? Address)> links = [("store.link.homepage", details?.Homepage), ("store.link.publisher", details?.PublisherUrl), ("store.link.notes", details?.NotesUrl), ("store.link.privacy", details?.PrivacyUrl)];
        if (links.Any(link => link.Address is not null))
            AddText(Texts.Get("store.links"), "Nova.Subtitle", new(0, 16, 0, 8));
        foreach (var (key, address) in links)
            if (address is not null)
                AddButton(Texts.Get(key), () => _shell.Open(address)).ToolTip = address;
    }

    private TextBlock AddText(string text, string style, Thickness margin)
    {
        var block = new TextBlock { Text = text, Margin = margin };
        block.SetResourceReference(StyleProperty, style);
        (block.TextWrapping, block.TextTrimming) = (TextWrapping.Wrap, TextTrimming.None);
        DetailsBody.Children.Add(block);
        return block;
    }

    private Button AddButton(string text, Action action, string style = "Nova.Button")
    {
        var button = new Button { Content = text, Margin = new(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Stretch };
        button.SetResourceReference(StyleProperty, style);
        button.Click += (_, _) => action();
        DetailsBody.Children.Add(button);
        return button;
    }

    private void AddFact(string key, string? value)
    {
        if (value is null)
            return;
        AddText(Texts.Get(key), "Nova.Caption", new(0, 6, 0, 0));
        AddText(value, "Nova.Body", new(0, 1, 0, 0)).FontSize = 13;
    }

    // Aufträge
    private void OnJobs(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (StoreJob job in e.OldItems ?? Array.Empty<StoreJob>())
            Jobs.Items.Remove(Jobs.Items.Cast<JobRow>().First(row => row.Job == job));
        foreach (StoreJob job in e.NewItems ?? Array.Empty<StoreJob>())
            Jobs.Items.Add(new JobRow(job));
        ShowJobs();
        JobsScroll.ScrollToBottom();
    }

    private void ShowJobs() => JobsPanel.Visibility = Jobs.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnClearJobs(object sender, RoutedEventArgs e) => Store.Queue.ClearFinished();

    private void OnCancelJob(object sender, RoutedEventArgs e) => Store.Queue.Cancel(((JobRow)((FrameworkElement)sender).DataContext).Job);

    // Quellen
    private async Task ShowSourcesAsync()
    {
        Sources.Children.Clear();
        try
        {
            var sources = await Store.Source.SourcesAsync(CancellationToken.None);
            Sources.Children.Clear();
            foreach (var source in sources)
                Sources.Children.Add(Row(source));
        }
        catch (Exception error)
        {
            Log.Error("Paketquellen nicht gelesen", error);
            Sources.Children.Clear();
            var text = new TextBlock { Text = Texts.Get("store.missing"), Margin = new(2, 0, 0, 0) };
            text.SetResourceReference(StyleProperty, "Nova.Body");
            Sources.Children.Add(text);
        }
    }

    private SettingRow Row(StoreSource source)
    {
        List<string> facts = [source.Address, Texts.Get(source.IsPredefined ? "store.source.predefined" : "store.source.added"), Texts.Get(source.IsTrusted ? "store.source.trusted" : "store.source.untrusted")];
        if (source.Updated is { } updated)
            facts.Add(Texts.Format("store.source.updated", updated.ToLocalTime().ToString("g", Texts.Culture)));
        var row = new SettingRow { Icon = source.IsTrusted ? "shield" : "globe", Title = source.Name, Description = string.Join("  ·  ", facts) };
        if (!source.IsKnown)
            row.Description += $"  ·  {Texts.Get("store.source.unknown")}";
        if (source.Agreements.Count == 0)
            return row;
        var toggle = new NovaSwitch { IsChecked = Store.Data.HasAccepted(source) };
        AutomationProperties.SetName(toggle, source.Name);
        toggle.Click += (_, _) =>
        {
            var on = toggle.IsChecked == true;
            if ((!on || NovaDialog.Confirm(Texts.Format("store.agreements", source.Name), Describe(source.Agreements), Texts.Get("store.agree")))
                && _shell.System.Try(() => Store.Data.SetAccepted(source, on)))
                _ = Store.RefreshAsync();
            else
                toggle.IsChecked = !on;
        };
        row.Description += $"  ·  {Texts.Get("store.source.agreements")}";
        row.Content = toggle;
        return row;
    }
}
