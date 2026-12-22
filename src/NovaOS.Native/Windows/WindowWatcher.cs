using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Meldet Änderungen an Fenstern
public sealed class WindowWatcher : IDisposable
{
    private const uint OutOfContext = 0, Location = 0x800B, Root = 2;
    private readonly User32.WinEventCallback _callback;
    private readonly List<nint> _hooks = [];
    private nint _moves;

    public WindowWatcher()
    {
        _callback = OnEvent;
        Hook(0x0003, 0x0003);   // Vordergrund
        Hook(0x000B, 0x000B);   // Verschieben beendet
        Hook(0x0016, 0x0017);   // Minimiert
        Hook(0x8000, 0x8003);   // Erzeugt, zerstört, ein- und ausgeblendet
        Hook(0x800C, 0x800C);   // Titel
        Hook(0x8017, 0x8018);   // Virtueller Desktop
    }

    public bool IsActive => _hooks.Count > 0;

    // Auch Lageänderungen ohne Ziehen melden, etwa Win+Umschalt+Pfeil
    public bool TracksMoves
    {
        get => _moves != 0;
        set
        {
            if (value == TracksMoves)
                return;
            if (value)
                _moves = User32.SetWinEventHook(Location, Location, 0, _callback, 0, 0, OutOfContext);
            else
            {
                User32.UnhookWinEvent(_moves);
                _moves = 0;
            }
        }
    }

    public event Action? Changed;
    public event Action? ForegroundChanged;
    public event Action? Moved;

    public void Dispose()
    {
        TracksMoves = false;
        foreach (var hook in _hooks)
            User32.UnhookWinEvent(hook);
        _hooks.Clear();
    }

    private void Hook(uint first, uint last)
    {
        var hook = User32.SetWinEventHook(first, last, 0, _callback, 0, 0, OutOfContext);
        if (hook != 0)
            _hooks.Add(hook);
    }

    private void OnEvent(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (objectId != 0 || childId != 0 || window == 0)
            return;
        if (type == Location)
        {
            if (User32.GetAncestor(window, Root) == window)
                Moved?.Invoke();
            return;
        }
        if (type == 0x0003)
            ForegroundChanged?.Invoke();
        Changed?.Invoke();
    }
}
