using NovaOS.Core.Mvvm;
using NovaOS.Core.Search;

namespace NovaOS.Core.Settings;

public enum NovaModule { Desktop, Dock, Launcher, Explorer, Settings, Gaming, Store, Monitor, Privacy, Update, Clean, Restore }

public sealed class ModuleSettings : ObservableObject
{
    private List<NovaModule> _off = [];

    public List<NovaModule> Off { get => _off; set => Set(ref _off, value); }
}

// Ein- und ausschaltbare Bestandteile
public static class NovaModules
{
    public static readonly IReadOnlyList<NovaModule> All = Enum.GetValues<NovaModule>();
    private static readonly NovaModule[] Surfaces = [NovaModule.Desktop, NovaModule.Dock, NovaModule.Launcher];

    // Gehört immer dazu
    public static bool IsRequired(NovaModule module) => module is NovaModule.Settings or NovaModule.Restore;

    // Mindestens eine sichtbare Oberfläche
    public static bool IsUsable(IReadOnlyCollection<NovaModule> modules) => modules.Any(Surfaces.Contains);

    public static bool IsOn(NovaSettings settings, NovaModule module) => module switch
    {
        NovaModule.Desktop => settings.Desktop.Enabled,
        NovaModule.Dock => settings.Dock.Enabled,
        _ => IsRequired(module) || !settings.Modules.Off.Contains(module),
    };

    public static HashSet<NovaModule> Active(NovaSettings settings) => All.Where(module => IsOn(settings, module)).ToHashSet();

    // false = nicht abschaltbar
    public static bool Set(NovaSettings settings, NovaModule module, bool on)
    {
        if (IsOn(settings, module) == on)
            return true;
        if (IsRequired(module) || (!on && Active(settings) is var active && active.Remove(module) && !IsUsable(active)))
            return false;
        switch (module)
        {
            case NovaModule.Desktop:
                settings.Desktop.Enabled = on;
                break;
            case NovaModule.Dock:
                settings.Dock.Enabled = on;
                break;
            default:
                settings.Modules.Off = on ? settings.Modules.Off.Where(other => other != module).ToList() : [.. settings.Modules.Off, module];
                break;
        }
        return true;
    }

    public static void Apply(NovaSettings settings, IReadOnlySet<NovaModule> modules)
    {
        foreach (var on in new[] { true, false })
            foreach (var module in All.Where(module => modules.Contains(module) == on))
                Set(settings, module, on);
    }

    // Ziel eines Suchtreffers oder einer Einstellungsseite
    public static bool Shows(NovaSettings settings, string target)
    {
        var name = target.StartsWith(SettingsIndex.ToolPrefix, StringComparison.Ordinal) ? target[SettingsIndex.ToolPrefix.Length..]
            : target.StartsWith(SettingsIndex.NovaPrefix, StringComparison.Ordinal) ? target[SettingsIndex.NovaPrefix.Length..] : null;
        return name is null or "desktop" or "dock" || !Enum.TryParse<NovaModule>(name, ignoreCase: true, out var module) || IsOn(settings, module);
    }
}
