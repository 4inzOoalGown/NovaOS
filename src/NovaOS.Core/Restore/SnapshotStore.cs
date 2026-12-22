using System.Globalization;
using System.Text.Json;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;

namespace NovaOS.Core.Restore;

public enum SnapshotReason { Daily, Import, Reset, Restore, Manual, Setup }

public sealed record Snapshot(string Path, DateTime Time, SnapshotReason Reason);

// Automatische Sicherungen der NovaOS-Einstellungen
public sealed class SnapshotStore(string folder)
{
    public const int Limit = 15;
    private const string Format = "yyyyMMdd-HHmmss";

    public string Folder => folder;

    public IReadOnlyList<Snapshot> List()
    {
        try
        {
            return !Directory.Exists(folder) ? [] : Directory.EnumerateFiles(folder, "*.json").Select(Parse).OfType<Snapshot>()
                .OrderByDescending(snapshot => snapshot.Time).ThenByDescending(snapshot => snapshot.Path, StringComparer.Ordinal).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // false = unverändert seit der letzten Sicherung oder nicht möglich
    public bool Save(NovaSettings settings, SnapshotReason reason, DateTime now)
    {
        try
        {
            var text = JsonFile.ToText(settings);
            var all = List();
            if (all.Count > 0 && File.ReadAllText(all[0].Path) == text)
                return false;
            if (reason == SnapshotReason.Daily && all.Any(snapshot => snapshot.Time.Date == now.Date && snapshot.Reason == SnapshotReason.Daily))
                return false;
            var path = PathOf(now, reason);
            while (File.Exists(path))
                path = PathOf(now = now.AddSeconds(1), reason);
            JsonFile.Write(path, settings);
            foreach (var old in List().Skip(Limit))
                File.Delete(old.Path);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Sicherung nicht angelegt", error);
            return false;
        }
    }

    public static NovaSettings Read(Snapshot snapshot) => JsonFile.Read<NovaSettings>(snapshot.Path) ?? throw new JsonException();

    private string PathOf(DateTime time, SnapshotReason reason) =>
        Path.Combine(folder, $"{time.ToString(Format, CultureInfo.InvariantCulture)}-{reason.ToString().ToLowerInvariant()}.json");

    private static Snapshot? Parse(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return name.Length > Format.Length + 1 && name[Format.Length] == '-'
            && DateTime.TryParseExact(name[..Format.Length], Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            && Enum.TryParse<SnapshotReason>(name[(Format.Length + 1)..], ignoreCase: true, out var reason) && Enum.IsDefined(reason)
                ? new Snapshot(path, time, reason) : null;
    }
}
