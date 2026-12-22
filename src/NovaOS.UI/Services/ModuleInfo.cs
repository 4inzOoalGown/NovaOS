using NovaOS.Core.Localization;
using NovaOS.Core.Settings;

namespace NovaOS.UI.Services;

// Name, Symbol und Beschreibung eines Bestandteils
public static class ModuleInfo
{
    public static string Title(NovaModule module) => module == NovaModule.Gaming ? "Nova Gaming Hub" : $"Nova {module}";

    public static string Description(NovaModule module) => Texts.Get($"module.{module.ToString().ToLowerInvariant()}");

    public static string Icon(NovaModule module) => module switch
    {
        NovaModule.Desktop => "image",
        NovaModule.Dock => "dock",
        NovaModule.Launcher => "apps",
        NovaModule.Explorer => "folder",
        NovaModule.Settings => "settings",
        NovaModule.Gaming => "gamepad",
        NovaModule.Store => "store",
        NovaModule.Monitor => "cpu",
        NovaModule.Privacy => "shield",
        NovaModule.Update => "restart",
        NovaModule.Clean => "trash",
        _ => "backup",
    };
}
