using NovaOS.Core.Settings;

namespace NovaOS.Core.Gaming;

// Eigene Spiele, Favoriten, Spielzeit und Profile
public sealed class GameStore
{
    private sealed class Content
    {
        public List<OwnGame>? Own { get; set; }
        public Dictionary<string, GameData>? Data { get; set; }
    }

    private readonly string _path;
    private readonly List<OwnGame> _own;
    private readonly Dictionary<string, GameData> _data;

    public GameStore(string path)
    {
        _path = path;
        if (!JsonFile.TryRead<Content>(path, out var content))
            JsonFile.TryRead(JsonFile.BackupPath(path), out content);
        _own = (content?.Own ?? []).Where(game => !string.IsNullOrWhiteSpace(game?.Id) && !string.IsNullOrWhiteSpace(game.Name) && !string.IsNullOrWhiteSpace(game.Path)).DistinctBy(game => game.Id).ToList();
        _data = (content?.Data ?? []).Where(pair => pair.Value is not null).ToDictionary();
    }

    public IEnumerable<Game> Own => _own.Select(game => new Game(game.Id, game.Name, GameSource.Own, game.Path) { Arguments = game.Arguments, Icon = game.Path });

    public GameData Of(string id) => _data.GetValueOrDefault(id) ?? new GameData();

    public void Set(string id, GameData data)
    {
        if (data == new GameData())
            _data.Remove(id);
        else
            _data[id] = data;
        Save();
    }

    // Ohne Speichern, Save folgt später
    public void AddTime(string id, TimeSpan time, DateTime now)
    {
        var data = Of(id);
        _data[id] = data with { Seconds = data.Seconds + (long)Math.Round(time.TotalSeconds), Last = now };
    }

    // null = Pfad schon vorhanden
    public string? Add(string name, string path, string? arguments = null)
    {
        if (_own.Any(game => game.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            return null;
        var game = new OwnGame($"own:{Guid.NewGuid():N}", name.Trim(), path, arguments);
        _own.Add(game);
        Save();
        return game.Id;
    }

    public void Rename(string id, string name)
    {
        var index = _own.FindIndex(game => game.Id == id);
        if (index < 0 || string.IsNullOrWhiteSpace(name))
            return;
        _own[index] = _own[index] with { Name = name.Trim() };
        Save();
    }

    public void Remove(string id)
    {
        if (_own.RemoveAll(game => game.Id == id) == 0)
            return;
        _data.Remove(id);
        Save();
    }

    public void Save() => JsonFile.Write(_path, new Content { Own = _own, Data = _data }, keepBackup: true);
}
