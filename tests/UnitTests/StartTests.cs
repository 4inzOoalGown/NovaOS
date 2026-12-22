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
