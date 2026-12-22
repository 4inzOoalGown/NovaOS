using System.Security.Cryptography;
using System.Text;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Store;

// Favoriten und angenommene Bedingungen von Paketquellen
public sealed class StoreData
{
    private sealed class Content
    {
        public List<string>? Favorites { get; set; }
        public Dictionary<string, string>? Accepted { get; set; }
    }

    private readonly string _path;
    private readonly List<string> _favorites;
    private readonly Dictionary<string, string> _accepted;

    public StoreData(string path)
    {
        _path = path;
        if (!JsonFile.TryRead<Content>(path, out var content))
            JsonFile.TryRead(JsonFile.BackupPath(path), out content);
        _favorites = (content?.Favorites ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _accepted = (content?.Accepted ?? []).Where(pair => pair.Value is not null).ToDictionary();
    }

    public IReadOnlyList<string> Favorites => _favorites;

    public bool IsFavorite(string id) => _favorites.Contains(id, StringComparer.OrdinalIgnoreCase);

    public void SetFavorite(string id, bool on)
    {
        _favorites.RemoveAll(other => other.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (on)
            _favorites.Add(id);
        Save();
    }

    // Gilt nur für genau diesen Wortlaut
    public bool HasAccepted(StoreSource source)
    {
        lock (_accepted)
            return source.IsKnown && (source.Agreements.Count == 0 || _accepted.GetValueOrDefault(source.Id) == Fingerprint(source));
    }

    public void SetAccepted(StoreSource source, bool on)
    {
        lock (_accepted)
        {
            if (on)
                _accepted[source.Id] = Fingerprint(source);
            else
                _accepted.Remove(source.Id);
            Save();
        }
    }

    private void Save() => JsonFile.Write(_path, new Content { Favorites = _favorites, Accepted = _accepted }, keepBackup: true);

    private static string Fingerprint(StoreSource source) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', source.Agreements.SelectMany(item => new[] { item.Label, item.Text, item.Url })))));
}
