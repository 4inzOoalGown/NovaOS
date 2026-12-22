using NovaOS.Native.Interop;

namespace NovaOS.Native.Windows;

// Meldet Änderungen an Fenstern
public sealed class WindowWatcher : IDisposable
{
    private const uint OutOfContext = 0;
    private readonly User32.WinEventCallback _callback;
    private readonly List<nint> _hooks = [];

    public WindowWatcher()
    {
        _callback = OnEvent;
        Hook(0x0003, 0x0003);   // Vordergrund
        Hook(0x0016, 0x0017);   // Minimiert
        Hook(0x8000, 0x8003);   // Erzeugt, zerstört, ein- und ausgeblendet
        Hook(0x800C, 0x800C);   // Titel
        Hook(0x8017, 0x8018);   // Virtueller Desktop
    }

    public bool IsActive => _hooks.Count > 0;

    public event Action? Changed;
    public event Action? ForegroundChanged;

    public void Dispose()
    {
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
        if (type == 0x0003)
            ForegroundChanged?.Invoke();
        Changed?.Invoke();
    }
}
