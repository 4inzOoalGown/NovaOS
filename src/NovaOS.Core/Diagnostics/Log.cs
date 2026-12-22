namespace NovaOS.Core.Diagnostics;

// Lokales Protokoll, wird nie übertragen
public static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly Lock Gate = new();
    private static string? _path;

    public static string? FilePath => _path;

    public static void Open(string path)
    {
        lock (Gate)
        {
            _path = path;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                Shorten(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _path = null;
            }
        }
    }

    public static void Close()
    {
        lock (Gate)
            _path = null;
    }

    public static void Info(string text) => Write("INFO  ", text);

    public static void Error(string text, Exception? error = null) =>
        Write("FEHLER", error is null ? text : $"{text}: {error}");

    private static void Shorten(string path)
    {
        if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
            File.Move(path, path + ".old", overwrite: true);
    }

    private static void Write(string level, string text)
    {
        lock (Gate)
        {
            if (_path is null)
                return;
            try
            {
                File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {text}{Environment.NewLine}");
                Shorten(_path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
