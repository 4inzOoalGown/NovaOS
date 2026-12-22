using NovaOS.Core.Changes;

namespace NovaOS.Core.Gaming;

// Energiesparplan während des Spielens, danach wieder der alte
public sealed class GamingMode
{
    private readonly WindowsChanges _changes;

    // Rest eines Absturzes sofort zurücknehmen
    public GamingMode(IValueStore store, string path, ChangeJournal? journal = null)
    {
        _changes = new WindowsChanges(store, path, journal);
        if (_changes.Entries.Count > 0)
            _changes.RestoreAll();
    }

    public bool IsOn { get; private set; }

    // plan null = Energiesparplan nicht ändern
    public void Enter(string? plan)
    {
        IsOn = true;
        if (Guid.TryParse(plan, out var id))
            _changes.Set(PowerKeys.Prefix, PowerKeys.Active, new StoredValue("Guid", id.ToString()));
        else
            _changes.RestoreAll();
    }

    public void Leave()
    {
        IsOn = false;
        _changes.RestoreAll();
    }

    public static bool Wanted(bool automatic, ModeChoice choice) => choice == ModeChoice.On || (choice == ModeChoice.Default && automatic);
}
