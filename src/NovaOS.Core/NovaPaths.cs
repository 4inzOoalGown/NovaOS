namespace NovaOS.Core;

// Alle Dateien von NovaOS liegen im Benutzerprofil
public sealed class NovaPaths(string root)
{
    public const string Override = "NOVAOS_DATA";

    public string Root { get; } = root;
    public string Settings => Path.Combine(Root, "settings.json");
    public string History => Path.Combine(Root, "history.json");
    public string Session => Path.Combine(Root, "session.json");
    public string Log => Path.Combine(Root, "logs", "novaos.log");
    public string Check => Path.Combine(Root, "logs", "check.txt");
    public string Designs => Path.Combine(Root, "designs");
    public string Changes => Path.Combine(Root, "changes.json");
    public string Startup => Path.Combine(Root, "startup.json");
    public string Games => Path.Combine(Root, "games.json");
    public string Store => Path.Combine(Root, "store.json");
    public string GamingChanges => Path.Combine(Root, "gaming.json");
    public string Usage => Path.Combine(Root, "usage.json");
    public string Journal => Path.Combine(Root, "journal.json");
    public string Snapshots => Path.Combine(Root, "backups");
    public string ParkedStartup => Path.Combine(Root, "startup");

    public static NovaPaths Default() => new(
        Environment.GetEnvironmentVariable(Override) is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NovaOS"));
}
