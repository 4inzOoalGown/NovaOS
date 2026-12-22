using System.Windows.Media;
using NovaOS.Core.Changes;
using NovaOS.Core.Localization;
using NovaOS.Core.Layout;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Mvvm;
using NovaOS.UI.Services;

namespace NovaOS.Monitor;

public sealed class ProcessRow(ProcessUsage usage, AppService apps) : ObservableObject
{
    private ImageSource? _icon;
    private bool _requested;

    public ProcessUsage Usage { get; private set; } = usage;
    public ProcessSample Process => Usage.Process;
    public string Name => Process.Name;
    public int Id => Process.Id;
    public string Cpu => Usage.Cpu is { } value ? value.ToString("0.0", Texts.Culture) + " %" : "–";
    public override string ToString() => $"{Name}, {Cpu}, {Memory}";
    public string Memory => $"{(Process.Memory / 1048576.0).ToString("N0", Texts.Culture)} MB";
    public string Disk => Usage.Disk is { } value ? ByteRate.Format(value, Texts.Culture) : "–";
    public int Threads => Process.Threads;
    public bool CanEnd => !ProtectedItems.IsProcess(Id, Name);

    public ImageSource? Icon
    {
        get
        {
            if (!_requested && Process.Path is { } path)
                Load(path);
            return _icon;
        }
    }

    public void Update(ProcessUsage usage)
    {
        Usage = usage;
        foreach (var name in new[] { nameof(Cpu), nameof(Memory), nameof(Disk), nameof(Threads) })
            Raise(name);
    }

    private async void Load(string path)
    {
        _requested = true;
        try
        {
            _icon = await apps.PathIconAsync(path, 32);
            Raise(nameof(Icon));
        }
        catch (OperationCanceledException)
        {
        }
    }
}

public sealed record StartupRow(StartupEntry Entry, ParkedStartup? Parked = null)
{
    public bool IsOn => Parked is null;
    public bool CanSwitch => StartupSwitch.CanSwitch(Entry);
    public string Name => Entry.Name;
    public string Command => Entry.Command;
    public override string ToString() => $"{Name}, {Source}";
    public string Source => Texts.Get(Entry.Source switch
    {
        StartupSource.UserRegistry => "startup.user",
        StartupSource.MachineRegistry => "startup.machine",
        StartupSource.UserFolder => "startup.userfolder",
        _ => "startup.machinefolder",
    });
}

public sealed record ServiceRow(ServiceEntry Service)
{
    public string Title => Service.Title;
    public string Name => Service.Name;
    public override string ToString() => $"{Title}, {State}, {Start}";
    public string State => Texts.Get($"service.{Service.State.ToString().ToLowerInvariant()}");
    public string Start => Texts.Get($"service.start.{Service.Start.ToString().ToLowerInvariant()}");
    public bool IsRunning => Service.State == ServiceState.Running;
    public bool IsProtected => ProtectedItems.IsService(Service.Name);
    public bool CanStop => IsRunning && Service.AcceptsStop && !IsProtected;
    public bool CanStart => Service is { State: ServiceState.Stopped, Start: not ServiceStart.Disabled };
}
