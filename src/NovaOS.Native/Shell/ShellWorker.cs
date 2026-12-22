using System.Collections.Concurrent;

namespace NovaOS.Native.Shell;

// STA-Thread für Shell-Aufrufe
public sealed class ShellWorker : IDisposable
{
    private readonly BlockingCollection<Action> _queue = [];

    public ShellWorker()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "NovaOS Shell" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public Task<T> Run<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _queue.Add(() =>
            {
                try
                {
                    completion.SetResult(work());
                }
                catch (Exception error)
                {
                    completion.SetException(error);
                }
            });
        }
        catch (InvalidOperationException)
        {
            completion.SetCanceled();
        }
        return completion.Task;
    }

    public void Dispose() => _queue.CompleteAdding();

    private void Run()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
            work();
    }
}
