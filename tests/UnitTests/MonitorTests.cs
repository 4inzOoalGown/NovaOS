using NovaOS.Core.Monitoring;

namespace NovaOS.UnitTests;

public sealed class MonitorTests
{
    private static ProcessSample P(int id, string name, double? cpu = null, long? disk = null, long memory = 100) =>
        new(id, name, memory, 1, cpu is { } seconds ? TimeSpan.FromSeconds(seconds) : null, disk);

    [Fact]
    public void Usage_is_the_difference_between_two_samples()
    {
        var usage = ProcessTable.Compare([P(1, "a", 10, 1000), P(2, "b", 5)], [P(1, "a", 12, 5000), P(2, "b"), P(3, "neu", 9)], TimeSpan.FromSeconds(2), 4);
        Assert.Equal((25.0, 2000.0), (usage[0].Cpu, usage[0].Disk));
        Assert.Null(usage[1].Cpu);
        Assert.Null(usage[2].Cpu);
        Assert.Null(ProcessTable.Compare([P(1, "alt", 10)], [P(1, "neu", 12)], TimeSpan.FromSeconds(2), 4)[0].Cpu);
        Assert.Null(ProcessTable.Compare([P(1, "a", 10)], [P(1, "a", 12)], TimeSpan.Zero, 4)[0].Cpu);
        Assert.Equal(0, ProcessTable.Compare([P(1, "a", 12)], [P(1, "a", 10)], TimeSpan.FromSeconds(2), 4)[0].Cpu);
    }

    [Fact]
    public void Processes_are_sorted_and_filtered()
    {
        ProcessUsage[] all = [new(P(7, "Zebra", memory: 5), 1, null), new(P(3, "Äpfel", memory: 9), null, 4), new(P(5, "zebra", memory: 7), 30, 2)];
        int[] Ids(string filter, ProcessColumn column, bool descending) => ProcessTable.Arrange(all, filter, column, descending).Select(item => item.Process.Id).ToArray();
        Assert.Equal([5, 7, 3], Ids("", ProcessColumn.Cpu, true));
        Assert.Equal([3, 5, 7], Ids("", ProcessColumn.Memory, true));
        Assert.Equal([3, 5, 7], Ids("", ProcessColumn.Id, false));
        Assert.Equal([5, 7], Ids("ZEB", ProcessColumn.Name, false));
        Assert.Equal([3], Ids("apfel", ProcessColumn.Name, false));
        Assert.Equal([7], Ids("7", ProcessColumn.Name, false));
    }

    [Theory]
    [InlineData(4, "System", true)]
    [InlineData(900, "LSASS", true)]
    [InlineData(900, "msmpeng", true)]
    [InlineData(900, "notepad", false)]
    public void Windows_processes_are_protected(int id, string name, bool expected) => Assert.Equal(expected, ProtectedItems.IsProcess(id, name));

    [Fact]
    public void Security_and_update_services_are_protected()
    {
        Assert.All(new[] { "WinDefend", "mpssvc", "wuauserv", "BDESVC", "rpcss" }, name => Assert.True(ProtectedItems.IsService(name)));
        Assert.False(ProtectedItems.IsService("Spooler"));
    }

    [Fact]
    public void Series_keeps_the_newest_values()
    {
        var series = new Series(3);
        foreach (var value in new double?[] { 1, 9, null, 4 })
            series.Add(value);
        Assert.Equal([9, null, 4], series.Values);
        Assert.Equal(9, series.Peak);
        Assert.Equal(0, new Series(2).Peak);
        Assert.Equal(1024, Series.Scale(10, 1024));
        Assert.Equal(4096, Series.Scale(3000, 1024));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\A\\a.exe\" --hidden", "C:\\Program Files\\A\\a.exe")]
    [InlineData("C:\\Program Files\\A\\a.exe -x b.exe", "C:\\Program Files\\A\\a.exe")]
    [InlineData("C:\\a.executor\\b.exe", "C:\\a.executor\\b.exe")]
    [InlineData("rundll32 x,y", "rundll32")]
    [InlineData("  ", null)]
    [InlineData("\"kaputt", null)]
    public void Program_is_read_from_a_command_line(string command, string? program) => Assert.Equal(program, CommandLine.Program(command));
}
