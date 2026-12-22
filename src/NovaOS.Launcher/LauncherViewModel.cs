using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Search;
using NovaOS.Core.Settings;
using NovaOS.UI.Services;

namespace NovaOS.Launcher;

// Zeile in den Suchergebnissen
public sealed class ResultItem(SearchResult result, AppItem? app) : ObservableObject
{
    public SearchResult Result { get; } = result;
    public AppItem? App { get; } = app;
    public string Title => Result.Kind == SearchKind.Calculation ? "= " + Result.Title : Result.Title;
    public string Icon => Result.Kind == SearchKind.Calculation ? "calculator" : "settings";
    public string Kind => Texts.Get(Result.Kind switch
    {
        SearchKind.Calculation => "search.calculation",
        SearchKind.App => "search.app",
        _ => Result.Target!.StartsWith(SettingsIndex.NovaPrefix, StringComparison.Ordinal) ? "search.nova" : "search.windows",
    });
}

public enum LauncherView { Home, All, Results }

public sealed class LauncherViewModel : ObservableObject
{
    private const int RecentCount = 6;
    private readonly INovaShell _shell;
    private readonly Dictionary<string, AppItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private string _query = "";
    private int _selected = -1;
    private bool _showAll;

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

    public ObservableCollection<AppItem> Pinned { get; } = [];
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

    public LauncherView View => !string.IsNullOrWhiteSpace(Query) ? LauncherView.Results : ShowAll ? LauncherView.All : LauncherView.Home;
    public bool HasRecent => Recent.Count > 0;
    public bool HasPinned => Pinned.Count > 0;
    public bool HasResults => Results.Count > 0;
    public bool IsLoading => _shell.Apps.Catalog.Apps.Count == 0;

    public void Reset()
    {
        Query = "";
        ShowAll = false;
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
                if (target.StartsWith(SettingsIndex.NovaPrefix, StringComparison.Ordinal))
                    _shell.OpenSettings(target[SettingsIndex.NovaPrefix.Length..]);
                else
                    _shell.Open(target);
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
        Fill(Pinned, _shell.Settings.Current.Launcher.Pinned.Select(pin => pin.Id));
        var all = new CollectionViewSource { Source = catalog.Apps.Select(app => ItemOf(app.Id)!).OrderBy(app => app.Group == "#" ? 0 : 1).ToList() };
        all.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AppItem.Group)));
        AllApps = all.View;
        Raise(nameof(AllApps));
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
        foreach (var result in SearchEngine.Search(Query, _shell.Apps.Catalog, _shell.Apps.History.CountOf, culture: Texts.Culture))
            Results.Add(new ResultItem(result, result.App is null ? null : ItemOf(result.App.Id)));
        Selected = Results.Count > 0 ? 0 : -1;
        Raise(nameof(HasResults));
        RaiseView();
    }

    private void RaiseView() => Raise(nameof(View));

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
