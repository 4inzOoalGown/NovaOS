using System.Security;
using Microsoft.Win32;
using NovaOS.Core.Apps;
using NovaOS.Core.Gaming;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Gaming;

public static class InstalledGames
{
    private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static List<Game> Read(IReadOnlyList<AppEntry> apps)
    {
        var steam = Text(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamPath")
            ?? Text(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", "InstallPath");
        return
        [
            .. steam is { Length: > 0 } && Path.IsPathFullyQualified(steam) ? Libraries.Steam(Path.GetFullPath(steam)) : [],
            .. Libraries.Epic(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests")),
            .. Libraries.Xbox(FixedDrives(), apps),
            .. Libraries.BattleNet(UninstallEntries()),
        ];
    }

    // Gilt bis zum Aufheben oder Programmende
    public static void StayAwake(bool system, bool display) =>
        Kernel32.SetThreadExecutionState(Kernel32.Continuous | (system ? Kernel32.SystemRequired : 0) | (display ? Kernel32.DisplayRequired : 0));

    private static List<string> FixedDrives()
    {
        try
        {
            return DriveInfo.GetDrives().Where(drive => drive is { DriveType: DriveType.Fixed, IsReady: true }).Select(drive => drive.RootDirectory.FullName).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static List<Libraries.UninstallEntry> UninstallEntries()
    {
        var result = new List<Libraries.UninstallEntry>();
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            try
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var list = root.OpenSubKey(Uninstall);
                foreach (var name in list?.GetSubKeyNames() ?? [])
                {
                    using var entry = list!.OpenSubKey(name);
                    string Value(string field) => entry?.GetValue(field) as string ?? "";
                    result.Add(new(Value("DisplayName"), Value("Publisher"), Value("UninstallString"), Value("InstallLocation"), Value("DisplayIcon")));
                }
            }
            catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException)
            {
            }
        return result;
    }

    private static string? Text(RegistryHive hive, RegistryView view, string path, string name)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var key = root.OpenSubKey(path);
            return key?.GetValue(name) as string;
        }
        catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
