using NovaOS.Core.Localization;
using NovaOS.Core.Updates;

namespace NovaOS.Core.Changes;

// Verständliche Bezeichnungen für das Änderungsprotokoll
public static class ChangeNames
{
    public static string Title(string key, string name)
    {
        if (key == StartupSwitch.RunKey)
            return Texts.Format("journal.startup", name);
        if (key.StartsWith(PowerKeys.Prefix, StringComparison.Ordinal))
            return Texts.Get(name == PowerKeys.Active ? "energy.plan" : name.StartsWith("display", StringComparison.Ordinal) ? "energy.display" : "energy.sleep");
        if (key.StartsWith(UpdateRules.MachinePrefix, StringComparison.Ordinal))
            return $"Windows Update: {(UpdateRules.TextOf(name) is { } text ? Texts.Get(text) : name)}";
        var item = Privacy.Items.FirstOrDefault(item => item.Values.Any(value => value.Key == key && value.Name == name));
        return item is null ? name : Texts.Get($"privacy.{item.Id}");
    }

    // Zusammengehörige Werte werden nur gemeinsam zurückgenommen
    public static string Group(string key, string name) =>
        key.StartsWith(UpdateRules.MachinePrefix, StringComparison.Ordinal) ? Texts.Get("journal.updates") : Title(key, name);

    public static string Value(StoredValue? value) => value is null ? Texts.Get("journal.empty") : value.Data.Length > 60 ? value.Data[..60] + "…" : value.Data;
}
