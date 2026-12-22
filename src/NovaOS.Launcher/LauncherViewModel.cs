using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using NovaOS.Core.Apps;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Search;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Launcher;

// Zeile in den Suchergebnissen
public sealed class ResultItem(SearchResult result, AppItem? app, AppService apps) : ObservableObject
{
    private ImageSource? _picture;
    private bool _requested;

    public SearchResult Result { get; } = result;
    public AppItem? App { get; } = app;
    public string Title => Result.Kind == SearchKind.Calculation ? "= " + Result.Title : Result.Title;
    public override string ToString() => $"{Title}, {Kind}";
    public string Detail => Result.Path is { } path ? FileSearch.FolderOf(path) : "";
    public string Icon => Result.Kind switch
    {
        SearchKind.Calculation => "calculator",
        SearchKind.Window => "window",
        SearchKind.File => "file",
        SearchKind.Folder => "folder",
        _ => "settings",
    };
    public string Kind => Texts.Get(Result.Kind switch
    {
        SearchKind.Calculation => "search.calculation",
        SearchKind.App => "search.app",
        SearchKind.Window => "search.window",
        SearchKind.File => "search.file",
        SearchKind.Folder => "search.folder",
        _ when Result.Target!.StartsWith(SettingsIndex.ToolPrefix, StringComparison.Ordinal) => "search.tool",
        _ => Result.Target!.StartsWith(SettingsIndex.NovaPrefix, StringComparison.Ordinal) ? "search.nova" : "search.windows",
    });

    // Symbol der Datei oder des Fensters
    public ImageSource? Picture
    {
        get
        {
            if (!_requested)
                Load();
            return _picture;
        }
    }

    public bool HasPicture => _picture is not null;

    private async void Load()
    {
        _requested = true;
        try
        {
            _picture = Result switch
            {
                { Path: { } path } => await apps.FileIconAsync(path, 64),
                { Kind: SearchKind.Window } => AppService.WindowIcon(Result.Window),
                _ => null,
            };
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (_picture is null)
            return;
        Raise(nameof(Picture));
        Raise(nameof(HasPicture));
    }
}

public enum LauncherView { Home, All, Results, Folder }

public enum DropHint { None, Before, After, Into }

// Angeheftete Anwendung oder Ordner
public sealed class PinTile(PinnedApp pin, AppItem? app, IReadOnlyList<AppItem> apps) : ObservableObject
{
    private DropHint _hint;

    public PinnedApp Pin { get; } = pin;
    public AppItem? App { get; } = app;
    public IReadOnlyList<AppItem> Apps { get; } = apps;
    public IReadOnlyList<AppItem> Preview { get; } = apps.Take(4).ToList();
    public string Id => Pin.Id;
    public bool IsFolder => Pin.IsFolder;
    public string Name => IsFolder ? Pin.Name : App?.Name ?? Pin.Name;
    public DropHint Hint { get => _hint; set => Set(ref _hint, value); }
}

public sealed class CategoryChip(string? key, string name, bool isSelected)
{
    // null = alle Anwendungen
    public string? Key { get; } = key;
    public string Name { get; } = name;
    public bool IsSelected { get; } = isSelected;
}

public sealed class LauncherViewModel : ObservableObject
{
    private const int RecentCount = 6;
    private readonly INovaShell _shell;
    private readonly Dictionary<string, AppItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private string _query = "";
    private int _selected = -1;
    private bool _showAll, _isSearchingFiles;
    private string? _folderId, _category;
    private CancellationTokenSource? _fileSearch;

    public LauncherViewModel(INovaShell shell)
    {
        _shell = shell;
        shell.Apps.CatalogChanged += () =>
        {
            _items.Clear();
            Refresh();
        };
        shell.Apps.Launched += RefreshRecent;
        shell.Settings.Changed += (section, _) =>
        {
            if (section is null or LauncherSettings)
                Refresh();
        };
        Texts.Changed += Refresh;
        Refresh();
    }

    public ObservableCollection<PinTile> Pinned { get; } = [];
    public ObservableCollection<PinTile> FolderApps { get; } = [];
    public ObservableCollection<AppItem> Recent { get; } = [];
    public ObservableCollection<ResultItem> Results { get; } = [];
    public ICollectionView? AllApps { get; private set; }
    public string UserName { get; } = Environment.UserName;

    public string Query
    {
        get => _query;
        set
        {
            if (Set(ref _query, value))
                Search();
        }
    }

    public int Selected { get => _selected; set => Set(ref _selected, value); }

    public bool ShowAll
    {
        get => _showAll;
        set
        {
            if (Set(ref _showAll, value))
                RaiseView();
        }
    }

    public LauncherView View => !string.IsNullOrWhiteSpace(Query) ? LauncherView.Results
        : ShowAll ? LauncherView.All
        : OpenFolder is not null ? LauncherView.Folder : LauncherView.Home;

    public PinTile? OpenFolder => _folderId is null ? null : Pinned.FirstOrDefault(tile => tile.IsFolder && tile.Id == _folderId);

    public string FolderName
    {
        get => OpenFolder?.Name ?? "";
        set
        {
            if (OpenFolder is { } folder && value != folder.Name)
                Pins = PinBoard.Rename(Pins, folder.Id, value);
        }
    }

    public IReadOnlyList<CategoryChip> Chips { get; private set; } = [];
    public bool IsCategoryEmpty => _category is not null && AllApps?.IsEmpty == true;

    // null = alle Anwendungen
    public string? Category
    {
        get => _category;
        set
        {
            if (!Set(ref _category, value))
                return;
            RefreshChips();
            AllApps?.Refresh();
            Raise(nameof(IsCategoryEmpty));
        }
    }

    private List<PinnedApp> Pins { get => _shell.Settings.Current.Launcher.Pinned; set => _shell.Settings.Current.Launcher.Pinned = value; }
    private List<AppCategory> AllCategories { get => _shell.Settings.Current.Launcher.Categories; set => _shell.Settings.Current.Launcher.Categories = value; }
    public bool HasRecent => Recent.Count > 0;
    public bool HasPinned => Pinned.Count > 0;
    public bool HasResults => Results.Count > 0 || IsSearchingFiles;
    public bool IsSearchingFiles { get => _isSearchingFiles; private set => Set(ref _isSearchingFiles, value); }
    public bool IsLoading => _shell.Apps.Catalog.Apps.Count == 0;

    public void Reset()
    {
        Query = "";
        ShowAll = false;
        CloseFolder();
    }

    public void Open(PinTile folder)
    {
        _folderId = folder.IsFolder ? folder.Id : null;
        ShowFolder();
    }

    public void CloseFolder()
    {
        _folderId = null;
        ShowFolder();
    }

    // Ablegen neben oder auf einem anderen Eintrag
    public void Drop(PinTile source, PinTile target, DropHint hint)
    {
        if (source == target || hint == DropHint.None)
            return;
        if (OpenFolder is { } folder)
        {
            var apps = folder.Pin.Apps!.Select(app => app.Id).ToList();
            Pins = PinBoard.MoveInFolder(Pins, folder.Id, source.Id, Slot(apps, source.Id, target.Id, hint));
        }
        else if (hint == DropHint.Into)
            Pins = PinBoard.Group(Pins, source.Id, target.Id, Texts.Get("launcher.folder.new"));
        else
            Pins = PinBoard.Move(Pins, source.Id, Slot(Pins.Select(pin => pin.Id).ToList(), source.Id, target.Id, hint));
    }

    // Eine Stelle nach links oder rechts
    public void Shift(PinTile tile, int by)
    {
        if (OpenFolder is { } folder)
            Pins = PinBoard.MoveInFolder(Pins, folder.Id, tile.Id, folder.Pin.Apps!.FindIndex(app => app.Id == tile.Id) + by);
        else
            Pins = PinBoard.Move(Pins, tile.Id, Pins.FindIndex(pin => pin.Id == tile.Id) + by);
    }

    public void Group(string appId, string targetId) => Pins = PinBoard.Group(Pins, appId, targetId, Texts.Get("launcher.folder.new"));

    public void Ungroup(string appId) => Pins = PinBoard.Ungroup(Pins, appId);

    public void Dissolve(PinTile folder) => Pins = PinBoard.Remove(Pins, folder.Id);

    public bool IsIn(string category, string appId) => Categories.Has(AllCategories, category, appId);

    public void ToggleCategory(string category, string appId) => AllCategories = Categories.Toggle(AllCategories, category, appId);

    public void AddCategory(string? name, string? appId = null)
    {
        if (Categories.CleanName(name) is not { } clean)
            return;
        var categories = Categories.Add(AllCategories, clean);
        AllCategories = appId is null || Categories.Has(categories, clean, appId) ? categories : Categories.Toggle(categories, clean, appId);
    }

    public void RenameCategory(string category, string? name)
    {
        var selected = _category == category;
        AllCategories = Categories.Rename(AllCategories, category, name);
        if (selected && Categories.CleanName(name) is { } clean && Categories.Find(AllCategories, clean) is not null)
            Category = clean;
    }

    public void RemoveCategory(string category) => AllCategories = Categories.Remove(AllCategories, category);

    // Zielstelle
    private static int Slot(List<string> ids, string source, string target, DropHint hint)
    {
        var from = ids.IndexOf(source);
        var to = ids.IndexOf(target) + (hint == DropHint.After ? 1 : 0);
        return from >= 0 && from < to ? to - 1 : to;
    }

    // Startet das Ergebnis; false = Startmenü bleibt offen
    public bool Run(ResultItem? item)
    {
        switch (item?.Result)
        {
            case { App: { } app }:
                _shell.Apps.Launch(app);
                return true;
            case { Target: { } target }:
                if (target.StartsWith(SettingsIndex.ToolPrefix, StringComparison.Ordinal))
                    _shell.OpenTool(Enum.Parse<NovaTool>(target[SettingsIndex.ToolPrefix.Length..], ignoreCase: true));
                else if (target.StartsWith(SettingsIndex.NovaPrefix, StringComparison.Ordinal))
                    _shell.OpenSettings(target[SettingsIndex.NovaPrefix.Length..]);
                else
                    _shell.Open(target);
                return true;
            case { Kind: SearchKind.Window } window:
                WindowActions.Activate(window.Window);
                return true;
            case { Path: { } path }:
                _shell.Open(path);
                return true;
            case { Kind: SearchKind.Calculation } calculation:
                System.Windows.Clipboard.SetDataObject(calculation.Title);
                return false;
            default:
                return false;
        }
    }

    private void Refresh()
    {
        var catalog = _shell.Apps.Catalog;
        Pinned.Clear();
        foreach (var pin in Pins)
        {
            var apps = (pin.Apps ?? []).Select(app => ItemOf(app.Id)).OfType<AppItem>().ToList();
            if (pin.IsFolder ? apps.Count > 0 : ItemOf(pin.Id) is not null)
                Pinned.Add(new PinTile(pin, pin.IsFolder ? null : ItemOf(pin.Id), apps));
        }
        ShowFolder();
        if (_category is not null && Categories.Find(AllCategories, _category) is null)
            _category = null;
        var all = new CollectionViewSource { Source = catalog.Apps.Select(app => ItemOf(app.Id)!).OrderBy(app => app.Group == "#" ? 0 : 1).ToList() };
        all.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AppItem.Group)));
        AllApps = all.View;
        AllApps.Filter = item => _category is null || Categories.Has(AllCategories, _category, ((AppItem)item).App.Id);
        Raise(nameof(AllApps));
        RefreshChips();
        Raise(nameof(IsCategoryEmpty));
        Raise(nameof(HasPinned));
        Raise(nameof(IsLoading));
        RefreshRecent();
        Search();
    }

    private void RefreshRecent()
    {
        Fill(Recent, _shell.Settings.Current.Launcher.ShowRecent
            ? _shell.Apps.History.Recent().Where(id => _shell.Apps.Catalog.Find(id) is not null).Take(RecentCount)
            : []);
        Raise(nameof(HasRecent));
    }

    private void Search()
    {
        Results.Clear();
        foreach (var result in SearchEngine.Search(Query, _shell.Apps.Catalog, _shell.Apps.History.CountOf, culture: Texts.Culture, windows: _shell.Windows.Windows, shows: target => NovaModules.Shows(_shell.Settings.Current, target)))
            Results.Add(new ResultItem(result, result.App is null ? null : ItemOf(result.App.Id), _shell.Apps));
        Selected = Results.Count > 0 ? 0 : -1;
        SearchFiles(Query);
        Raise(nameof(HasResults));
        RaiseView();
    }

    // Dateisuche im Hintergrund
    private async void SearchFiles(string query)
    {
        _fileSearch?.Cancel();
        _fileSearch = null;
        IsSearchingFiles = false;
        if (!_shell.Settings.Current.Launcher.SearchFiles || query.Trim().Length < 2)
            return;
        var search = _fileSearch = new CancellationTokenSource();
        IsSearchingFiles = true;
        try
        {
            await Task.Delay(180, search.Token);
            var hits = await Task.Run(() => FileFinder.Find(query, search.Token), search.Token);
            if (search.IsCancellationRequested)
                return;
            foreach (var hit in hits)
                Results.Add(new ResultItem(new SearchResult(hit.IsFolder ? SearchKind.Folder : SearchKind.File, FileSearch.NameOf(hit.Path), hit.Score, Path: hit.Path), null, _shell.Apps));
            if (Selected < 0 && Results.Count > 0)
                Selected = 0;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Dateisuche fehlgeschlagen", error);
        }
        if (_fileSearch == search)
        {
            _fileSearch = null;
            IsSearchingFiles = false;
            Raise(nameof(HasResults));
        }
    }

    private void RaiseView() => Raise(nameof(View));

    private void ShowFolder()
    {
        FolderApps.Clear();
        if (OpenFolder is { } folder)
            foreach (var app in folder.Apps)
                FolderApps.Add(new PinTile(new PinnedApp(app.App.Id, app.Name), app, []));
        else
            _folderId = null;
        Raise(nameof(OpenFolder));
        Raise(nameof(FolderName));
        RaiseView();
    }

    private void RefreshChips()
    {
        Chips = [new CategoryChip(null, Texts.Get("launcher.category.all"), _category is null),
            .. AllCategories.Select(category => new CategoryChip(category.Name, category.Name, category.Name == _category))];
        Raise(nameof(Chips));
        Raise(nameof(Category));
    }

    private void Fill(ObservableCollection<AppItem> target, IEnumerable<string> ids)
    {
        target.Clear();
        foreach (var item in ids.Select(ItemOf).OfType<AppItem>())
            target.Add(item);
    }

    private AppItem? ItemOf(string id)
    {
        if (_items.TryGetValue(id, out var item))
            return item;
        return _shell.Apps.Catalog.Find(id) is { } app ? _items[id] = new AppItem(app, _shell.Apps, 72) : null;
    }
}
