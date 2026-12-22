using System.Windows;
using System.Windows.Media;
using NovaOS.Core.Gaming;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.UI.Services;

namespace NovaOS.Gaming;

// Kachel eines Spiels
public sealed class GameTile : ObservableObject
{
    private const int CoverHeight = 412;

    private readonly AppService _apps;
    private ImageSource? _cover, _icon;
    private bool _loaded;

    public GameTile(Game game, GamingService gaming, AppService apps)
    {
        (Game, _apps) = (game, apps);
        Data = gaming.Store.Of(game.Id);
        IsRunning = gaming.Running?.Id == game.Id;
    }

    public Game Game { get; }
    public GameData Data { get; }
    public bool IsRunning { get; }
    public string Name => Game.Name;
    public string Info => GameList.Time(Game, Data) is { } time ? GameTexts.Duration(time) : GameTexts.Source(Game.Source);
    public Visibility FavoriteVisibility => Data.Favorite ? Visibility.Visible : Visibility.Collapsed;
    public Visibility RunningVisibility => IsRunning ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SymbolVisibility => _cover is null && _icon is null ? Visibility.Visible : Visibility.Collapsed;

    public ImageSource? Cover
    {
        get
        {
            Load();
            return _cover;
        }
    }

    public ImageSource? Icon
    {
        get
        {
            Load();
            return _icon;
        }
    }

    private async void Load()
    {
        if (_loaded)
            return;
        _loaded = true;
        if (Game.Cover is { } cover && await Task.Run(() => Pictures.Load(cover, CoverHeight)) is { } picture)
        {
            _cover = picture;
            Raise(nameof(Cover));
        }
        else if (Game.Icon is { } path && await _apps.PathIconAsync(path, 96) is { } icon)
        {
            _icon = icon;
            Raise(nameof(Icon));
            Raise(nameof(SymbolVisibility));
        }
    }
}

public static class GameTexts
{
    public static string Source(GameSource source) => source switch
    {
        GameSource.BattleNet => "Battle.net",
        GameSource.Own => Texts.Get("gaming.own"),
        _ => source.ToString(),
    };

    public static string Duration(TimeSpan time) => time.TotalMinutes < 1 ? Texts.Get("gaming.time.short")
        : time.TotalHours < 1 ? Texts.Format("gaming.time.minutes", (int)time.TotalMinutes)
        : Texts.Format("gaming.time.hours", (int)time.TotalHours, time.Minutes);
}
