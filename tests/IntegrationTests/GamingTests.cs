using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NovaOS.Core;
using NovaOS.Core.Changes;
using NovaOS.Core.Gaming;
using NovaOS.Core.Performance;
using NovaOS.Desktop;
using NovaOS.Gaming;
using NovaOS.Native.Gaming;
using NovaOS.Native.Monitoring;
using NovaOS.UI.Services;

namespace NovaOS.IntegrationTests;

public sealed class GamingTests
{
    [Fact]
    public void Installed_games_and_controllers_are_read_without_errors()
    {
        Assert.All(InstalledGames.Read([]), game => Assert.False(string.IsNullOrWhiteSpace(game.Name)));
        new Gamepad().Read(0);
        Assert.Contains(Environment.ProcessPath!, ProcessReader.Paths());
    }

    [Fact]
    public async Task Playing_a_game_is_noticed_and_leaves_no_trace()
    {
        var folder = Directory.CreateTempSubdirectory("nova-test").FullName;
        var program = Path.Combine(folder, "Testspiel.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), program);
        try
        {
            await WpfHost.Run(async () =>
            {
                var values = new MemoryValues();
                var (old, fast) = (new StoredValue("Guid", Guid.NewGuid().ToString()), Guid.NewGuid().ToString());
                values.Write(PowerKeys.Prefix, PowerKeys.Active, old);
                using var shell = new NovaShell(new NovaPaths(Path.Combine(folder, "nova")), safeMode: true, Dispatcher.CurrentDispatcher, values: values, gameInterval: TimeSpan.FromMilliseconds(400));
                await shell.StartAsync(null);
                shell.Settings.Current.Gaming.Plan = fast;
                var id = shell.Gaming.Store.Add("Testspiel", program, "/k")!;
                shell.Gaming.Refresh();
                shell.OpenTool(NovaTool.Gaming);
                await Task.Delay(500);
                var window = Application.Current.Windows.OfType<GamingWindow>().Single();
                window.Run(PadAction.Down);
                var tile = Assert.IsType<GameTile>(window.Tiles.SelectedItem);
                Assert.Equal(id, tile.Game.Id);
                window.Run(PadAction.Favorite);
                Assert.True(shell.Gaming.Store.Of(id).Favorite);
                InterfaceTests.Save("Spiele", window);

                Assert.False(shell.Gaming.IsModeOn);
                window.Run(PadAction.Accept);
                Assert.True(await WpfHost.Until(() => shell.Gaming.Running?.Id == id), "Spiel nicht erkannt");
                Assert.True(shell.Gaming.IsModeOn);
                Assert.Equal(fast, values.Read(PowerKeys.Prefix, PowerKeys.Active)!.Data);
                shell.Gaming.SetData(id, shell.Gaming.Store.Of(id) with { Profile = new GameProfile(ModeChoice.Off) });
                Assert.False(shell.Gaming.IsModeOn);
                Assert.Equal(old, values.Read(PowerKeys.Prefix, PowerKeys.Active));
                shell.Gaming.SetData(id, shell.Gaming.Store.Of(id) with { Profile = null });
                Assert.True(shell.Gaming.IsModeOn);
                await Task.Delay(1500);

                EndAll(program);
                Assert.True(await WpfHost.Until(() => shell.Gaming.Running is null), "Ende nicht erkannt");
                Assert.False(shell.Gaming.IsModeOn);
                Assert.Equal(old, values.Read(PowerKeys.Prefix, PowerKeys.Active));
                var data = shell.Gaming.Store.Of(id);
                Assert.InRange(data.Session!.Seconds, 1, 60);
                Assert.NotNull(data.Session.Memory);
                Assert.NotNull(data.Last);

                foreach (var page in new[] { "performance", "mode", "library" })
                {
                    shell.OpenTool(NovaTool.Gaming, page);
                    await Task.Delay(200);
                    InterfaceTests.Save($"Spiele {page}", window);
                }
                shell.Gaming.SetManual(BoostKind.Gaming);
                Assert.Equal(fast, values.Read(PowerKeys.Prefix, PowerKeys.Active)!.Data);
                shell.Dispose();
                Assert.Equal(old, values.Read(PowerKeys.Prefix, PowerKeys.Active));
            });
        }
        finally
        {
            EndAll(program);
            await Task.Delay(300, CancellationToken.None);
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void EndAll(string program)
    {
        foreach (var sample in ProcessReader.Read().Where(sample => program.Equals(sample.Path, StringComparison.OrdinalIgnoreCase)))
        {
            using var process = Process.GetProcessById(sample.Id);
            process.Kill();
            process.WaitForExit(3000);
        }
    }
}
