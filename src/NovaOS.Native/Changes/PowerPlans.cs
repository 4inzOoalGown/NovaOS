using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using NovaOS.Core.Changes;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Changes;

public sealed record PowerPlan(Guid Id, string Name);

// Energiesparpläne und Zeiten in Sekunden, 0 = nie
public static class PowerPlans
{
    public const string Key = PowerKeys.Prefix, Active = PowerKeys.Active;
    public static readonly string[] Times = ["display-ac", "sleep-ac", "display-dc", "sleep-dc"];

    private static readonly Guid Video = new("7516b95f-f776-4464-8c53-06167f40cc99"), VideoIdle = new("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");
    private static readonly Guid Sleep = new("238c9fa8-0aad-41ed-83f4-97be242c8f20"), SleepIdle = new("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");

    public static List<PowerPlan> List()
    {
        var result = new List<PowerPlan>();
        try
        {
            for (uint index = 0; ; index++)
            {
                var (id, size) = (Guid.Empty, 16u);
                if (PowrProf.PowerEnumerate(0, 0, 0, PowrProf.AccessScheme, index, ref id, ref size) != 0)
                    return result;
                uint length = 0;
                PowrProf.PowerReadFriendlyName(0, id, 0, 0, null, ref length);
                var name = new byte[length];
                if (length > 0 && PowrProf.PowerReadFriendlyName(0, id, 0, 0, name, ref length) == 0)
                    result.Add(new PowerPlan(id, Encoding.Unicode.GetString(name).TrimEnd('\0')));
            }
        }
        catch (EntryPointNotFoundException)
        {
            return result;
        }
    }

    public static Guid? Current()
    {
        try
        {
            if (PowrProf.PowerGetActiveScheme(0, out var pointer) != 0 || pointer == 0)
                return null;
            var id = Marshal.PtrToStructure<Guid>(pointer);
            Marshal.FreeHGlobal(pointer);
            return id;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    // plan leer = aktiver Plan
    internal static StoredValue? Read(string plan, string name)
    {
        if (name == Active)
            return Current() is { } id ? new StoredValue("Guid", id.ToString()) : null;
        try
        {
            if (!Guid.TryParse(plan, out var scheme) || Setting(name) is not var (group, setting, mains))
                return null;
            uint value;
            var status = mains ? PowrProf.PowerReadACValueIndex(0, scheme, group, setting, out value) : PowrProf.PowerReadDCValueIndex(0, scheme, group, setting, out value);
            return status == 0 ? StoredValue.Number(value) : null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    internal static void Write(string plan, string name, StoredValue value)
    {
        if (name == Active)
        {
            Check(PowrProf.PowerSetActiveScheme(0, Guid.Parse(value.Data)));
            return;
        }
        if (!Guid.TryParse(plan, out var scheme) || Setting(name) is not var (group, setting, mains) || !uint.TryParse(value.Data, out var seconds))
            throw new ArgumentException(name);
        Check(mains ? PowrProf.PowerWriteACValueIndex(0, scheme, group, setting, seconds) : PowrProf.PowerWriteDCValueIndex(0, scheme, group, setting, seconds));
        if (Current() == scheme)
            Check(PowrProf.PowerSetActiveScheme(0, scheme));
    }

    private static (Guid Group, Guid Setting, bool Mains)? Setting(string name) => name switch
    {
        "display-ac" => (Video, VideoIdle, true),
        "display-dc" => (Video, VideoIdle, false),
        "sleep-ac" => (Sleep, SleepIdle, true),
        "sleep-dc" => (Sleep, SleepIdle, false),
        _ => null,
    };

    private static void Check(uint status)
    {
        if (status != 0)
            throw new UnauthorizedAccessException(new Win32Exception((int)status).Message);
    }
}
