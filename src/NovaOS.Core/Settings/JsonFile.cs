using System.Text.Json;
using System.Text.Json.Serialization;

namespace NovaOS.Core.Settings;

// Lesen und atomares Schreiben von JSON-Dateien
public static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string BackupPath(string path) => path + ".bak";

    public static T? Read<T>(string path) where T : class
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, Options);
    }

    public static string ToText<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? FromText<T>(string text) where T : class => JsonSerializer.Deserialize<T>(text, Options);

    public static bool TryRead<T>(string path, out T? value) where T : class
    {
        value = null;
        try
        {
            if (File.Exists(path))
                value = Read<T>(path);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
        }
        return value is not null;
    }

    public static void Write<T>(string path, T value, bool keepBackup = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, value, Options);
            stream.Flush(flushToDisk: true);
        }
        if (keepBackup && File.Exists(path))
            File.Copy(path, BackupPath(path), overwrite: true);
        File.Move(temporary, path, overwrite: true);
    }
}
