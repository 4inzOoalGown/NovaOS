namespace NovaOS.Core.Monitoring;

public enum StartupSource { UserRegistry, MachineRegistry, UserFolder, MachineFolder }

public sealed record StartupEntry(string Name, string Command, StartupSource Source)
{
    public string? Program => CommandLine.Program(Command);
}

public enum ServiceState { Stopped, Starting, Stopping, Running, Paused, Unknown }

public enum ServiceStart { Automatic, Manual, Disabled, Unknown }

public sealed record ServiceEntry(string Name, string Title, ServiceState State, ServiceStart Start, int ProcessId, bool AcceptsStop);

public static class CommandLine
{
    private static readonly string[] Extensions = [".exe", ".com", ".bat", ".cmd", ".lnk"];

    // Programmpfad ohne Parameter
    public static string? Program(string command)
    {
        var text = command.Trim();
        if (text.Length == 0)
            return null;
        if (text[0] == '"')
            return text.IndexOf('"', 1) is > 1 and var end ? text[1..end] : null;
        var ends = Extensions.Select(extension => EndOf(text, extension)).Where(index => index > 0).ToList();
        return ends.Count > 0 ? text[..ends.Min()] : text.Split(' ')[0];
    }

    private static int EndOf(string text, string extension)
    {
        for (var index = text.IndexOf(extension, StringComparison.OrdinalIgnoreCase); index >= 0; index = text.IndexOf(extension, index + 1, StringComparison.OrdinalIgnoreCase))
            if (index + extension.Length is var end && (end == text.Length || text[end] == ' '))
                return end;
        return -1;
    }
}
