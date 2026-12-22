using System.Globalization;
using System.Security;
using Microsoft.Win32;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Updates;
using NovaOS.Native.Updates;

namespace NovaOS.Native.Changes;

// Registry des angemeldeten Benutzers, Energieeinstellungen und Update-Richtlinien
public sealed class WindowsValues : IValueStore
{
    public StoredValue? Read(string key, string name)
    {
        if (key.StartsWith(PowerPlans.Key, StringComparison.Ordinal))
            return PowerPlans.Read(key[PowerPlans.Key.Length..], name);
        using var opened = IsMachine(key) ? Registry.LocalMachine.OpenSubKey(key[UpdateRules.MachinePrefix.Length..]) : Registry.CurrentUser.OpenSubKey(key);
        if (opened?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not { } value)
            return null;
        var kind = opened.GetValueKind(name);
        return new StoredValue(kind.ToString(), value switch
        {
            int number => ((uint)number).ToString(CultureInfo.InvariantCulture),
            byte[] bytes => Convert.ToHexString(bytes),
            string[] lines => string.Join('\n', lines),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
        });
    }

    // Werte des Benutzers zuerst, danach alle übrigen mit einer einzigen Abfrage
    public void Apply(IReadOnlyList<ValueChange> changes)
    {
        foreach (var (key, name, value) in changes.Where(change => !IsMachine(change.Key)))
        {
            if (value is null)
                Delete(key, name);
            else
                Write(key, name, value);
        }
        var machine = changes.Where(change => IsMachine(change.Key)).ToList();
        if (machine.Count == 0)
            return;
        if (!machine.All(UpdateRules.IsAllowed))
            throw new NotSupportedException();
        var result = AdminTasks.Start(Environment.ProcessPath!, $"{StartOptions.PoliciesName}={UpdateRules.ToText(machine)}");
        if (result == AdminResult.Declined)
            throw new OperationCanceledException();
        if (result != AdminResult.Done || machine.Any(change => Read(change.Key, change.Name) != change.Value))
            throw new UnauthorizedAccessException($"Windows Update: {result}");
    }

    private static bool IsMachine(string key) => key.StartsWith(UpdateRules.MachinePrefix, StringComparison.Ordinal);

    public void Write(string key, string name, StoredValue value) => Guard(() =>
    {
        if (IsMachine(key))
            throw new NotSupportedException();
        if (key.StartsWith(PowerPlans.Key, StringComparison.Ordinal))
        {
            PowerPlans.Write(key[PowerPlans.Key.Length..], name, value);
            return;
        }
        var kind = Enum.Parse<RegistryValueKind>(value.Kind);
        using var opened = Registry.CurrentUser.CreateSubKey(key);
        opened.SetValue(name, kind switch
        {
            RegistryValueKind.DWord => (object)unchecked((int)uint.Parse(value.Data, CultureInfo.InvariantCulture)),
            RegistryValueKind.QWord => long.Parse(value.Data, CultureInfo.InvariantCulture),
            RegistryValueKind.Binary or RegistryValueKind.None => Convert.FromHexString(value.Data),
            RegistryValueKind.MultiString => value.Data.Split('\n'),
            _ => value.Data,
        }, kind);
    });

    public void Delete(string key, string name) => Guard(() =>
    {
        if (IsMachine(key))
            throw new NotSupportedException();
        if (key.StartsWith(PowerPlans.Key, StringComparison.Ordinal))
            return;
        using var opened = Registry.CurrentUser.OpenSubKey(key, writable: true);
        opened?.DeleteValue(name, throwOnMissingValue: false);
    });

    private static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (SecurityException error)
        {
            throw new UnauthorizedAccessException(error.Message, error);
        }
    }
}
