using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Updates;

namespace NovaOS.Native.Updates;

// Liest Windows Update über die dokumentierte Schnittstelle, installiert nichts
public sealed class WindowsUpdateAgent : IUpdateSource
{
    private const string Waiting = "IsInstalled=0 and IsHidden=0";
    private const string Everything = $"({Waiting} and DeploymentAction='Installation') or ({Waiting} and DeploymentAction='OptionalInstallation')";
    private const int OptionalInstallation = 4, Driver = 2, Uninstallation = 2;

    public Task<IReadOnlyList<UpdateItem>> SearchAsync() => Run<IReadOnlyList<UpdateItem>>(() =>
    {
        var searcher = Searcher();
        dynamic found;
        try
        {
            found = searcher.Search(Everything);
        }
        catch (COMException error) when (unchecked((uint)error.HResult) == 0x80240032)
        {
            found = searcher.Search(Waiting);
        }
        var result = new List<UpdateItem>();
        int count = found.Updates.Count;
        for (var index = 0; index < count; index++)
            result.Add(Read(found.Updates.Item(index)));
        return result.DistinctBy(item => item.Id).ToList();
    });

    public Task<IReadOnlyList<UpdateRecord>> HistoryAsync(int count) => Run<IReadOnlyList<UpdateRecord>>(() =>
    {
        var searcher = Searcher();
        int total = searcher.GetTotalHistoryCount();
        var result = new List<UpdateRecord>();
        if (total == 0)
            return result;
        var history = searcher.QueryHistory(0, Math.Min(total, count));
        int length = history.Count;
        for (var index = 0; index < length; index++)
        {
            var entry = history.Item(index);
            string title = Get<string>(() => entry.Title) ?? "";
            if (title.Length == 0)
                continue;
            result.Add(new UpdateRecord(title, Utc(Get<DateTime>(() => entry.Date)) ?? default, Get<int>(() => (int)entry.ResultCode) switch
            {
                2 => UpdateOutcome.Installed,
                3 => UpdateOutcome.InstalledWithErrors,
                4 => UpdateOutcome.Failed,
                5 => UpdateOutcome.Aborted,
                _ => UpdateOutcome.Unknown,
            }, Get<int>(() => (int)entry.Operation) == Uninstallation, Get<int>(() => (int)entry.HResult)));
        }
        return result;
    });

    public Task<UpdateStatus> StatusAsync() => Run(() =>
    {
        var system = Create("Microsoft.Update.SystemInfo");
        var results = Get<object>(() => Create("Microsoft.Update.AutoUpdate").Results) as dynamic;
        return new UpdateStatus(Get<bool>(() => system.RebootRequired),
            results is null ? null : Utc(Get<DateTime>(() => results.LastSearchSuccessDate)),
            results is null ? null : Utc(Get<DateTime>(() => results.LastInstallationSuccessDate)));
    });

    private static UpdateItem Read(dynamic update)
    {
        var categories = new List<string>();
        int count = Get<int>(() => update.Categories.Count);
        for (var index = 0; index < count; index++)
            if (Get<string>(() => update.Categories.Item(index).CategoryID) is { } category)
                categories.Add(category);
        var isDriver = Get<int>(() => (int)update.Type) == Driver;
        var severity = Get<string>(() => update.MsrcSeverity);
        var article = Get<int>(() => update.KBArticleIDs.Count) > 0 ? Get<string>(() => update.KBArticleIDs.Item(0)) : null;
        var link = Get<int>(() => update.MoreInfoUrls.Count) > 0 ? Get<string>(() => update.MoreInfoUrls.Item(0)) : null;
        return new UpdateItem((string)update.Identity.UpdateID, (string)update.Title, UpdateKinds.Of(isDriver, categories, severity))
        {
            IsOptional = Get<bool>(() => update.BrowseOnly) || Get<int>(() => (int)update.DeploymentAction) == OptionalInstallation,
            IsDownloaded = Get<bool>(() => update.IsDownloaded),
            NeedsRestart = Get<int>(() => (int)update.InstallationBehavior.RebootBehavior) != 0,
            Size = Get<long>(() => Convert.ToInt64(update.MaxDownloadSize, CultureInfo.InvariantCulture)),
            Article = article is null ? null : "KB" + article,
            Severity = string.IsNullOrEmpty(severity) ? null : severity,
            Description = Get<string>(() => update.Description),
            Link = link ?? Get<string>(() => update.SupportUrl),
            Maker = isDriver ? Get<string>(() => update.DriverManufacturer) : null,
            Published = Utc(Get<DateTime>(() => update.LastDeploymentChangeTime)),
        };
    }

    private static dynamic Searcher()
    {
        var session = Create("Microsoft.Update.Session");
        session.ClientApplicationID = "NovaOS";
        return session.CreateUpdateSearcher();
    }

    private static dynamic Create(string name) =>
        Activator.CreateInstance(Type.GetTypeFromProgID(name) ?? throw new UpdateException(unchecked((int)0x80040154)))!;

    // Eigenschaft fehlt oder ist nicht lesbar
    private static T? Get<T>(Func<dynamic?> read)
    {
        try
        {
            return read() is { } value ? (T)value : default;
        }
        catch (Exception error) when (error is COMException or RuntimeBinderException or InvalidCastException or NotImplementedException or ArgumentException or OverflowException)
        {
            return default;
        }
    }

    private static DateTime? Utc(DateTime time) => time.Year < 2000 ? null : DateTime.SpecifyKind(time, DateTimeKind.Utc);

    private static Task<T> Run<T>(Func<T> action) => Task.Run(() =>
    {
        try
        {
            return action();
        }
        catch (Exception error) when (error is COMException or RuntimeBinderException or InvalidCastException or NotImplementedException or UnauthorizedAccessException or ArgumentException or MissingMethodException or System.Reflection.TargetInvocationException)
        {
            Log.Error("Windows Update nicht gelesen", error);
            throw new UpdateException(error.HResult, error);
        }
    });
}
