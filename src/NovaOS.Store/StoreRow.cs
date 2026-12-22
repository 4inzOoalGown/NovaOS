using System.Windows;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Store;

namespace NovaOS.Store;

// Zeile eines Programms
public sealed class StoreRow(StorePackage package, bool canCheck, bool isChecked, bool isFavorite, Action<StoreRow> checkedChanged) : ObservableObject
{
    private bool _isChecked = isChecked;

    public StorePackage Package { get; } = package;
    public string Name => Package.Name;
    public string Letter => Package.Name.Length > 0 ? Package.Name[..1].ToUpperInvariant() : "?";
    public string Info => string.Join("  ·  ", new[] { Package.Publisher, Package.Id }.Where(text => !string.IsNullOrEmpty(text)));
    public string Status => StoreTexts.Status(Package);
    public override string ToString() => string.Join(", ", new[] { Name, Status }.Where(text => !string.IsNullOrEmpty(text)));
    public bool CanCheck { get; } = canCheck;
    public Visibility FavoriteVisibility { get; } = isFavorite ? Visibility.Visible : Visibility.Collapsed;

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (Set(ref _isChecked, value))
                checkedChanged(this);
        }
    }
}

// Zeile eines Auftrags
public sealed class JobRow : ObservableObject
{
    public JobRow(StoreJob job)
    {
        Job = job;
        job.PropertyChanged += (_, _) => Raise(string.Empty);
    }

    public StoreJob Job { get; }
    public string Name => Job.Package.Name;
    public string Status => StoreTexts.Job(Job);
    public double Percent => (Job.Fraction ?? 0) * 100;
    public Visibility BarVisibility => Job.Fraction is null || Job.IsOver ? Visibility.Collapsed : Visibility.Visible;
    public Visibility CancelVisibility => Job.IsOver ? Visibility.Collapsed : Visibility.Visible;
    public bool CanCancel => !Job.IsCancelling;
}

public static class StoreTexts
{
    public static string Status(StorePackage package) => package switch
    {
        { Installed: null } => package.Available ?? "",
        { HasUpdate: true } => $"{Version(package.Installed)} → {package.Available}",
        _ => Texts.Format("store.installed.version", Version(package.Installed)),
    };

    public static string Version(string version) => version.Length == 0 || version.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ? Texts.Get("store.version.unknown") : version;

    public static string Job(StoreJob job)
    {
        if (job.IsCancelling)
            return Texts.Get("store.job.cancelling");
        var kind = job.Kind.ToString().ToLowerInvariant();
        return job.Step switch
        {
            JobStep.Waiting => Texts.Get("store.job.waiting"),
            JobStep.Downloading => job.Fraction is { } value ? Texts.Format("store.job.downloading.percent", Math.Round(value * 100)) : Texts.Get("store.job.downloading"),
            JobStep.Running => Texts.Get($"store.job.{kind}"),
            JobStep.Done => Texts.Get($"store.job.{kind}.done"),
            JobStep.Restart => Texts.Get("store.job.restart"),
            JobStep.Cancelled => Texts.Get("store.job.cancelled"),
            _ => Failure(job.Result),
        };
    }

    private static string Failure(JobResult result)
    {
        var text = Texts.Get($"store.failed.{result.Failure.ToString().ToLowerInvariant()}");
        return result.Code == 0 ? text : $"{text} {Texts.Format("store.failed.code", result.Code < 0x10000 ? result.Code.ToString() : $"0x{result.Code:X8}")}";
    }
}
