namespace NovaOS.Core.Store;

public sealed record StoreCollection(string Name, IReadOnlyList<string> Ids);

// Feste Auswahl nach Kategorien, Angaben dazu kommen von WinGet
public static class StoreCollections
{
    public const string Source = "winget";

    public static IReadOnlyList<StoreCollection> All { get; } =
    [
        new("browsers", ["Mozilla.Firefox", "Brave.Brave", "Vivaldi.Vivaldi", "LibreWolf.LibreWolf", "Google.Chrome", "Opera.Opera"]),
        new("chat", ["Discord.Discord", "OpenWhisperSystems.Signal", "Telegram.TelegramDesktop", "TeamSpeakSystems.TeamSpeakClient", "Mozilla.Thunderbird", "Element.Element"]),
        new("media", ["VideoLAN.VLC", "Spotify.Spotify", "OBSProject.OBSStudio", "Audacity.Audacity", "HandBrake.HandBrake"]),
        new("creative", ["GIMP.GIMP.3", "Inkscape.Inkscape", "KDE.Krita", "BlenderFoundation.Blender"]),
        new("gaming", ["Valve.Steam", "EpicGames.EpicGamesLauncher", "GOG.Galaxy", "ElectronicArts.EADesktop", "Ubisoft.Connect", "PrismLauncher.PrismLauncher", "Playnite.Playnite"]),
        new("office", ["TheDocumentFoundation.LibreOffice", "SumatraPDF.SumatraPDF", "Obsidian.Obsidian", "Joplin.Joplin"]),
        new("development", ["Git.Git", "Microsoft.VisualStudioCode", "VSCodium.VSCodium", "GitHub.GitHubDesktop", "Python.Python.3.14", "OpenJS.NodeJS.LTS", "JetBrains.Toolbox", "Notepad++.Notepad++"]),
        new("tools", ["7zip.7zip", "Microsoft.PowerToys", "voidtools.Everything", "WinDirStat.WinDirStat", "ShareX.ShareX", "KeePassXCTeam.KeePassXC", "Bitwarden.Bitwarden", "CPUID.CPU-Z", "REALiX.HWiNFO"]),
    ];
}
