using System.Diagnostics;
using System.IO;
using NovaOS.Core.Monitoring;
using NovaOS.Native.Monitoring;

namespace NovaOS.IntegrationTests;

public sealed class MonitorTests
{
    [Fact]
    public async Task Own_process_is_measured()
    {
        var before = ProcessReader.Read();
        for (var watch = Stopwatch.StartNew(); watch.ElapsedMilliseconds < 400;)
            Math.Sqrt(watch.ElapsedTicks);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        var now = ProcessReader.Read();
        var own = ProcessTable.Compare(before, now, TimeSpan.FromMilliseconds(450), Environment.ProcessorCount).Single(item => item.Process.Id == Environment.ProcessId);
        Assert.True(own.Process.Memory > 1 << 20);
        Assert.True(own.Process.Threads > 0);
        Assert.Equal(Environment.ProcessPath, own.Process.Path, ignoreCase: true);
        Assert.InRange(own.Cpu ?? -1, 1, 100);
    }

    [Fact]
    public void Only_the_chosen_process_is_ended()
    {
        using var victim = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe")) { UseShellExecute = false })!;
        Assert.False(ProcessReader.End(new ProcessSample(victim.Id, "anderer Name", 0, 0)));
        Assert.False(ProcessReader.End(new ProcessSample(4, "System", 0, 0)));
        Assert.False(victim.HasExited);
        Assert.True(ProcessReader.End(new ProcessSample(victim.Id, victim.ProcessName, 0, 0)));
        Assert.True(victim.WaitForExit(5000));
    }

    [Fact]
    public async Task Services_are_listed_and_protected()
    {
        var services = ServiceReader.Read();
        Assert.NotNull(services);
        Assert.NotEmpty(services);
        Assert.All(services, service => Assert.NotEmpty(service.Name));
        Assert.Contains(services, service => service.State == ServiceState.Running);
        Assert.False(await ServiceReader.ControlAsync("WinDefend", start: false));
        Assert.False(await ServiceReader.ControlAsync("x\" & calc", start: true));
    }

    [Fact]
    public void Startup_entries_and_counters_are_plausible()
    {
        Assert.All(StartupReader.Read(), entry => Assert.NotEmpty(entry.Name));
        using var counters = new PerformanceReader();
        counters.Collect();
        Assert.True(counters.Gpu is null or (>= 0 and <= 100));
        Assert.True(counters.DiskRead is null or >= 0);
    }
}
