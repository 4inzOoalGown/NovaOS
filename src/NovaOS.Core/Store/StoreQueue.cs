using System.Collections.ObjectModel;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Mvvm;

namespace NovaOS.Core.Store;

// Auftrag in der Warteschlange
public sealed class StoreJob(JobKind kind, StorePackage package, bool agreed) : ObservableObject
{
    private JobStep _step;
    private double? _fraction;
    private bool _isCancelling;

    internal CancellationTokenSource Cancellation { get; } = new();
    internal bool Agreed { get; } = agreed;

    public JobKind Kind { get; } = kind;
    public StorePackage Package { get; } = package;
    public JobResult Result { get; private set; }
    public bool IsOver => Step is JobStep.Done or JobStep.Restart or JobStep.Failed or JobStep.Cancelled;

    public JobStep Step
    {
        get => _step;
        private set
        {
            if (Set(ref _step, value))
                Raise(nameof(IsOver));
        }
    }

    public double? Fraction { get => _fraction; private set => Set(ref _fraction, value); }
    public bool IsCancelling { get => _isCancelling; internal set => Set(ref _isCancelling, value); }

    internal void Report(JobProgress progress)
    {
        if (IsOver)
            return;
        Step = progress.Step;
        Fraction = progress.Fraction is { } value ? Math.Clamp(value, 0, 1) : null;
    }

    internal void Finish(JobResult result)
    {
        Result = result;
        IsCancelling = false;
        Fraction = null;
        Step = result.Step;
    }
}

// Aufträge nacheinander ausführen
public sealed class StoreQueue(IPackageSource source)
{
    private bool _running;

    public ObservableCollection<StoreJob> Jobs { get; } = [];
    public bool IsBusy => Jobs.Any(job => !job.IsOver);

    public event Action<StoreJob>? Finished;
    public event Action? Emptied;

    // null = für dieses Programm läuft schon ein Auftrag oder er ist nicht erlaubt
    public StoreJob? Add(JobKind kind, StorePackage package, bool agreed = false)
    {
        if (!StoreRules.Can(kind, package) || Jobs.Any(job => !job.IsOver && job.Package.Key == package.Key))
            return null;
        var added = new StoreJob(kind, package, agreed);
        Jobs.Add(added);
        if (!_running)
            _ = RunAsync();
        return added;
    }

    public void Cancel(StoreJob job)
    {
        if (job.IsOver)
            return;
        if (job.Step == JobStep.Waiting && !job.IsCancelling && Jobs.FirstOrDefault(other => !other.IsOver) != job)
            job.Finish(new JobResult(JobStep.Cancelled));
        else
        {
            job.IsCancelling = true;
            job.Cancellation.Cancel();
        }
    }

    public void CancelAll()
    {
        foreach (var job in Jobs.Reverse().ToList())
            Cancel(job);
    }

    public void ClearFinished()
    {
        foreach (var job in Jobs.Where(job => job.IsOver).ToList())
            Jobs.Remove(job);
    }

    private async Task RunAsync()
    {
        _running = true;
        while (Jobs.FirstOrDefault(job => !job.IsOver) is { } job)
        {
            JobResult result;
            try
            {
                result = await source.RunAsync(job.Kind, job.Package, job.Agreed, new Progress<JobProgress>(job.Report), job.Cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                result = new JobResult(JobStep.Cancelled);
            }
            catch (StoreUnavailableException error)
            {
                Log.Error($"{job.Kind} {job.Package.Id}", error);
                result = new JobResult(JobStep.Failed, JobFailure.Unavailable);
            }
            catch (Exception error)
            {
                Log.Error($"{job.Kind} {job.Package.Id}", error);
                result = new JobResult(JobStep.Failed, JobFailure.Unknown, (uint)error.HResult);
            }
            Log.Info($"{job.Kind} {job.Package.Id}: {result.Step} {result.Failure} 0x{result.Code:X8}");
            job.Finish(result);
            Finished?.Invoke(job);
        }
        _running = false;
        Emptied?.Invoke();
    }
}
