using NovaOS.Core.Gaming;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Performance;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class BoostTests
{
    private static ProgramUsage Program(string path, UsageVerdict verdict = UsageVerdict.Open, bool service = false) =>
        new(path[(path.LastIndexOf('\\') + 1)..^4], path, 100, [], TimeSpan.Zero, verdict, IsService: service);

    [Theory]
    [InlineData(@"C:\D\app-1.0.9\Discord.exe", @"c:\d\APP-1.0.12\discord.exe", true)]
    [InlineData(@"C:\V\vivaldi.exe", @"C:\V\vivaldi.exe", true)]
    [InlineData(@"C:\Spiel2\a.exe", @"C:\Spiel3\a.exe", false)]
    [InlineData(@"C:\A\a.exe", @"C:\B\a.exe", false)]
    public void Programs_are_recognised_after_an_update(string first, string second, bool same) => Assert.Equal(same, BoostPrograms.Same(first, second));

    [Fact]
    public void Choice_is_added_and_removed_once()
    {
        var chosen = BoostPrograms.With([], @"C:\D\app-1.0\d.exe", true);
        chosen = BoostPrograms.With(chosen, @"C:\D\app-1.1\d.exe", true);
        Assert.Equal([@"C:\D\app-1.1\d.exe"], chosen);
        Assert.Empty(BoostPrograms.With(chosen, @"C:\D\app-1.2\d.exe", false));
        Assert.False(BoostPrograms.IsChosen(chosen, null));
    }

    [Fact]
    public void Only_chosen_programs_close_and_never_windows_services_or_games()
    {
        string[] paths = [@"C:\V\v.exe", @"C:\W\w.exe", @"C:\S\s.exe", @"C:\N\n.exe", @"C:\Spiele\Eins\launcher\crash.exe"];
        List<ProgramUsage> programs = [Program(paths[0]), Program(paths[1], UsageVerdict.Windows), Program(paths[2], service: true), Program(paths[3], UsageVerdict.Nova), Program(paths[4]), Program(@"C:\X\x.exe")];
        List<Game> games = [new("1", "Eins", GameSource.Steam, "steam://1", @"C:\Spiele\Eins")];
        Assert.Equal([paths[0]], BoostPrograms.ToClose(programs, paths, path => GameList.IsGame(games, path)).Select(program => program.Path));
        Assert.Empty(BoostPrograms.ToClose(programs, [], _ => false));
    }

    [Fact]
    public void Settings_are_repaired()
    {
        var settings = new NovaSettings { Boost = null! };
        settings.Normalize();
        Assert.True(settings.Boost is { Reopen: true, Economy: true, EndHidden: false, Gaming.Count: 0, Ai.Count: 0 });
        settings.Boost.Ai = ["", null!, @"C:\a.exe", @"c:\A.exe"];
        settings.Boost.Gaming = null!;
        settings.Normalize();
        Assert.Equal([@"C:\a.exe"], settings.Boost.Ai);
        Assert.Empty(settings.Boost.Gaming);
    }
}
