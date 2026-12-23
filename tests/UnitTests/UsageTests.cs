using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Monitoring;

namespace NovaOS.UnitTests;

public sealed class UsageTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 23);
    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File => Path.Combine(_folder, "usage.json");

    private static ProcessSample P(int id, string name, string? path, long memory) => new(id, name, memory, 1, Path: path);

    private static StartupEntry Entry(string command) => new("Eintrag", command, StartupSource.UserRegistry);

    private static UsageSources Sources(ProcessSample[] processes, string[]? windows = null, StartupEntry[]? startup = null, ParkedStartup[]? parked = null, int[]? services = null) =>
        new(processes, (windows ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase), startup ?? [], parked ?? [], (services ?? []).ToHashSet(), [@"C:\Windows"], @"C:\Nova\NovaOS.exe");

    [Fact]
    public void Time_is_added_kept_for_a_month_and_cleared()
    {
        var log = new UsageLog(File);
        log.Add("Vivaldi", TimeSpan.FromSeconds(5), Today);
        log.Add("vivaldi", TimeSpan.FromSeconds(5), Today);
        log.Add("vivaldi", TimeSpan.FromSeconds(30), Today.AddDays(-7));
        log.Add("alt", TimeSpan.FromSeconds(5), Today.AddDays(-UsageLog.KeptDays));
        log.Add("", TimeSpan.FromSeconds(5), Today);
        Assert.Equal(3, log.Days);
        log.Save(Today);

        var again = new UsageLog(File);
        Assert.Equal(2, again.Days);
        Assert.Equal(10, again.Of("VIVALDI", Today.AddDays(-6)).TotalSeconds);
        Assert.Equal(40, again.Of("vivaldi", Today.AddDays(-7)).TotalSeconds);
        Assert.Equal(TimeSpan.Zero, again.Of("alt", DateOnly.MinValue));
        again.Save(Today);
        again.Clear();
        Assert.Empty(Directory.EnumerateFiles(_folder));
        Assert.Equal(0, new UsageLog(File).Days);
    }

    [Fact]
    public void Damaged_file_starts_empty()
    {
        System.IO.File.WriteAllText(File, "{ \"a\": null, \"b\": 3");
        Assert.Equal(0, new UsageLog(File).Days);
        System.IO.File.WriteAllText(File, "{ \"a\": null }");
        Assert.Equal(0, new UsageLog(File).Days);
    }

    [Fact]
    public void Programs_are_grouped_and_judged()
    {
        var log = new UsageLog(File);
        var sources = Sources(
            [P(10, "vivaldi", @"C:\V\vivaldi.exe", 300), P(11, "vivaldi", @"C:\V\VIVALDI.exe", 200), P(12, "Tray", @"C:\T\Tray.exe", 90), P(13, "dienst", @"C:\D\dienst.exe", 80),
                P(14, "offen", @"C:\O\offen.exe", 70), P(15, "hilfe", @"C:\H\hilfe.exe", 60), P(16, "explorer", @"C:\Windows\explorer.exe", 50), P(17, "geheim", null, 40),
                P(18, "NovaOS", @"C:\Nova\NovaOS.exe", 30), P(19, "fremd", @"C:\Windows.old\fremd.exe", 20)],
            windows: [@"c:\o\OFFEN.exe"], startup: [Entry(@"""C:\T\Tray.exe"" --still")], services: [13]);
        UsageVerdict Of(string name) => ProgramUsages.Build(sources, log, Today).Single(program => program.Name == name).Verdict;

        Assert.Equal((UsageVerdict.Background, UsageVerdict.Background), (Of("Tray"), Of("dienst")));
        for (var day = 0; day < ProgramUsages.DaysNeeded; day++)
            log.Add("vivaldi", TimeSpan.FromMinutes(2), Today.AddDays(-day));
        log.Add("offen", TimeSpan.FromSeconds(30), Today);
        var all = ProgramUsages.Build(sources, log, Today);
        Assert.Equal(("vivaldi", 500L, 2, 6.0), (all[0].Name, all[0].Memory, all[0].Processes.Count, all[0].Used.TotalMinutes));
        Assert.Equal((UsageVerdict.Used, UsageVerdict.Unused, UsageVerdict.Unused, UsageVerdict.Open), (Of("vivaldi"), Of("Tray"), Of("dienst"), Of("offen")));
        Assert.Equal((UsageVerdict.Unknown, UsageVerdict.Windows, UsageVerdict.Windows, UsageVerdict.Nova, UsageVerdict.Unknown), (Of("hilfe"), Of("explorer"), Of("geheim"), Of("NovaOS"), Of("fremd")));
        Assert.Equal(["vivaldi", "Tray", "offen", "hilfe", "fremd"], all.Where(program => program.CanEnd).Select(program => program.Name));
    }

    [Fact]
    public void Old_use_does_not_count_and_parked_startup_is_recognised()
    {
        var log = new UsageLog(File);
        for (var day = 0; day < 3; day++)
            log.Add("tray", TimeSpan.FromHours(1), Today.AddDays(-ProgramUsages.Period - day));
        var process = P(12, "Tray", @"C:\T\Tray.exe", 90);
        Assert.Equal(UsageVerdict.Unused, ProgramUsages.Build(Sources([process], startup: [Entry(@"C:\T\Tray.exe")]), log, Today)[0].Verdict);
        var parked = new ParkedStartup("Tray", StartupSource.UserRegistry, new StoredValue("String", @"C:\T\Tray.exe"), null);
        var program = ProgramUsages.Build(Sources([process], parked: [parked]), log, Today)[0];
        Assert.Equal((UsageVerdict.Unknown, false, parked), (program.Verdict, program.StartsItself, program.Parked));
    }

    [Theory]
    [InlineData(@"""C:\A B\Discord.exe"" --x", true)]
    [InlineData(@"C:\A\Update.exe --processStart Discord.exe", true)]
    [InlineData(@"C:\A\Update.exe --processStart=discord.exe", true)]
    [InlineData(@"C:\Start\Discord.lnk", true)]
    [InlineData("Discord.lnk", true)]
    [InlineData(@"C:\A\MyDiscord.exe", false)]
    [InlineData(@"C:\Discord.exe.alt\b.exe", false)]
    [InlineData("", false)]
    public void Startup_command_names_the_program(string command, bool expected) => Assert.Equal(expected, ProgramUsages.Starts(command, "Discord"));

    [Fact]
    public void Usage_file_is_removed_with_the_data()
    {
        var paths = new NovaPaths(Path.Combine(_folder, "daten"));
        var log = new UsageLog(paths.Usage);
        log.Add("a", TimeSpan.FromSeconds(5), Today);
        log.Save(Today);
        log.Save(Today);
        Assert.True(Core.Restore.OwnFiles.Delete(paths));
    }
}
