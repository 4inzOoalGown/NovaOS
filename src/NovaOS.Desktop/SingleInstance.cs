using NovaOS.Native.Windows;

namespace NovaOS.Desktop;

// Nur eine Instanz je Anmeldung
public sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle _show = new(false, EventResetMode.AutoReset, RunningNova.ShowName);
    private readonly EventWaitHandle _exit = new(false, EventResetMode.AutoReset, RunningNova.ExitName);
    private readonly Mutex _mutex;
    private readonly List<RegisteredWaitHandle> _waits = [];

    private readonly bool _isFirst;

    public SingleInstance() => _mutex = new Mutex(true, RunningNova.MutexName, out _isFirst);

    public bool IsFirst => _isFirst;

    public void SignalShow() => _show.Set();

    public void SignalExit() => _exit.Set();

    public void Listen(Action show, Action exit)
    {
        _show.Reset();
        _exit.Reset();
        _waits.Add(ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, false));
        _waits.Add(ThreadPool.RegisterWaitForSingleObject(_exit, (_, _) => exit(), null, Timeout.Infinite, false));
    }

    public void Dispose()
    {
        foreach (var wait in _waits)
            wait.Unregister(null);
        _show.Dispose();
        _exit.Dispose();
        if (IsFirst)
            _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
