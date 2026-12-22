using NovaOS.Core.Settings;

namespace NovaOS.Core.Setup;

public enum SetupProfile { Full, Desktop, Gaming, Custom }

public static class SetupProfiles
{
    private static readonly NovaModule[] Always = [NovaModule.Settings, NovaModule.Restore];

    public static IReadOnlySet<NovaModule> ModulesOf(SetupProfile profile) => (profile switch
    {
        SetupProfile.Desktop => [NovaModule.Desktop, NovaModule.Dock, NovaModule.Launcher, NovaModule.Explorer, .. Always],
        SetupProfile.Gaming => [NovaModule.Dock, NovaModule.Launcher, NovaModule.Gaming, NovaModule.Store, NovaModule.Monitor, NovaModule.Update, .. Always],
        _ => NovaModules.All,
    }).ToHashSet();

    public static SetupProfile Match(IReadOnlySet<NovaModule> modules) =>
        new[] { SetupProfile.Full, SetupProfile.Desktop, SetupProfile.Gaming }.Cast<SetupProfile?>().FirstOrDefault(profile => ModulesOf(profile!.Value).SetEquals(modules)) ?? SetupProfile.Custom;
}
