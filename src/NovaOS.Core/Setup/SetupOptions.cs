namespace NovaOS.Core.Setup;

public enum SetupAction { Ask, Install, Uninstall }

// Startparameter von NovaOS-Setup.exe
public sealed record SetupOptions(SetupAction Action = SetupAction.Ask, bool Quiet = false, bool DeleteData = false, string? Folder = null, SetupProfile? Profile = null, bool? Autostart = null, bool? DesktopLink = null, bool IsCopy = false, string? Unknown = null)
{
    public const string UninstallName = "--uninstall", QuietName = "--quiet", FolderName = "--folder", DeleteDataName = "--delete-data", CopyName = "--copy";

    public static SetupOptions Parse(IEnumerable<string> arguments)
    {
        var options = new SetupOptions();
        foreach (var argument in arguments)
        {
            var (name, value) = argument.Split('=', 2) is [var left, var right] ? (left, right) : (argument, null);
            options = name.ToLowerInvariant() switch
            {
                "--install" => options with { Action = SetupAction.Install },
                UninstallName => options with { Action = SetupAction.Uninstall },
                QuietName => options with { Quiet = true },
                DeleteDataName => options with { DeleteData = true },
                FolderName when !string.IsNullOrWhiteSpace(value) => options with { Folder = value },
                "--profile" when Enum.TryParse<SetupProfile>(value, ignoreCase: true, out var profile) && profile is >= SetupProfile.Full and < SetupProfile.Custom => options with { Profile = profile },
                "--autostart" => options with { Autostart = true },
                "--no-autostart" => options with { Autostart = false },
                "--desktop-link" => options with { DesktopLink = true },
                "--no-desktop-link" => options with { DesktopLink = false },
                CopyName => options with { IsCopy = true },
                _ => options with { Unknown = options.Unknown ?? argument },
            };
        }
        return options;
    }
}
