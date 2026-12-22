using NovaOS.Core;
using NovaOS.Core.Diagnostics;

namespace NovaOS.UnitTests;

public sealed class StartTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("nova-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Arguments_are_understood()
    {
        Assert.Equal(new StartOptions(StartCommand.Run, false, false, null, null), StartOptions.Parse([]));
        Assert.Equal(StartCommand.Exit, StartOptions.Parse(["--EXIT"]).Command);
        Assert.Equal((StartCommand.Check, false), (StartOptions.Parse(["--check"]).Command, StartOptions.Parse(["--check"]).Quiet));
        Assert.True(StartOptions.Parse(["--check=quiet"]).Quiet);
        Assert.Equal(StartCommand.Reset, StartOptions.Parse(["--reset"]).Command);
        var options = StartOptions.Parse(["--safe", "--no-glass", "--settings=dock", "--quatsch", "x"]);
        Assert.True(options is { SafeMode: true, NoGlass: true, Page: "dock", Unknown: "--quatsch" });
        Assert.Equal("appearance", StartOptions.Parse(["--settings"]).Page);
    }

    [Fact]
    public void Repeated_crashes_lead_to_safe_mode()
    {
        var path = Path.Combine(_folder, "session.json");
        SessionGuard Start()
        {
            var guard = new SessionGuard(path);
            guard.Begin();
            return guard;
        }

        Assert.False(Start().SafeModeAdvised);
        Assert.False(Start().SafeModeAdvised);
        var third = Start();
        Assert.True(third.SafeModeAdvised);
        third.End();
        Assert.Equal(0, Start().Crashes);
    }

    [Fact]
    public void Crashes_long_ago_do_not_count()
    {
        var path = Path.Combine(_folder, "session.json");
        for (var start = 0; start < 5; start++)
        {
            var guard = new SessionGuard(path);
            guard.Begin();
            Assert.False(guard.SafeModeAdvised);
            guard.SetReserved(7, true);
            guard.MarkStable();
            Assert.True(guard.MayRestart);
        }
        var last = new SessionGuard(path);
        last.Begin();
        Assert.Equal([7], last.Leftover);
    }

    [Fact]
    public void Only_frequent_errors_reach_the_limit()
    {
        var start = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        var rare = new ErrorLimit(5, TimeSpan.FromMinutes(5));
        Assert.All(Enumerable.Range(0, 50), index => Assert.False(rare.Add(start.AddMinutes(index * 2))));
        var often = new ErrorLimit(5, TimeSpan.FromMinutes(5));
        Assert.Equal([false, false, false, false, true], Enumerable.Range(0, 5).Select(index => often.Add(start.AddSeconds(index))));
    }

    [Fact]
    public void Log_stays_small_while_running()
    {
        var path = Path.Combine(_folder, "logs", "test.log");
        try
        {
            Log.Open(path);
            var line = new string('x', 100_000);
            for (var index = 0; index < 35; index++)
                Log.Info(line);
        }
        finally
        {
            Log.Close();
        }
        Assert.InRange(new FileInfo(path).Length, 1, 1_300_000);
        Assert.InRange(new FileInfo(path + ".old").Length, 1, 1_300_000);
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(path)!).Length);
    }

    [Fact]
    public void Reserved_space_is_remembered_after_a_crash()
    {
        var path = Path.Combine(_folder, "session.json");
        var crashed = new SessionGuard(path);
        crashed.Begin();
        crashed.SetReserved(10, true);
        crashed.SetReserved(20, true);
        crashed.SetReserved(10, false);

        var next = new SessionGuard(path);
        next.Begin();
        Assert.Equal([20], next.Leftover);
        next.SetReserved(30, true);
        next.End();
        var last = new SessionGuard(path);
        last.Begin();
        Assert.Empty(last.Leftover);
    }

    [Fact]
    public void Paths_can_be_redirected()
    {
        var paths = new NovaPaths(_folder);
        Assert.Equal(Path.Combine(_folder, "settings.json"), paths.Settings);
        Assert.StartsWith(_folder, paths.Log);
    }
}
