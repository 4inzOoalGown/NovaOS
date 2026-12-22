namespace NovaOS.Core.Apps;

public enum AppSource { AppsFolder, Shortcut }

// Id = AppUserModelID oder Pfad der Verknüpfung
public sealed record AppEntry(string Id, string Name, string? TargetPath = null, AppSource Source = AppSource.AppsFolder);
