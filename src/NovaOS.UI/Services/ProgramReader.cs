using System.IO;
using NovaOS.Core.Changes;
using NovaOS.Core.Monitoring;
using NovaOS.Core.Windowing;
using NovaOS.Native.Monitoring;
using NovaOS.Native.Windows;

namespace NovaOS.UI.Services;

// Laufende Programme mit Fenstern, Autostart und Diensten
public static class ProgramReader
{
    private static readonly string[] WindowsFolders =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender"),
    ];

    public static UsageSources Read(IReadOnlyList<ParkedStartup> parked) => new(
        ProcessReader.ReadPrivate(),
        WindowList.Snapshot().Where(WindowRules.BelongsInDock).Select(window => window.ExePath).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase),
        StartupReader.Read(), parked,
        (ServiceReader.Read() ?? []).Where(service => service.ProcessId > 0).Select(service => service.ProcessId).ToHashSet(),
        WindowsFolders, Environment.ProcessPath ?? "");

    public static List<WindowInfo> Windows(string path) =>
        WindowList.Snapshot().Where(window => WindowRules.BelongsInDock(window) && path.Equals(window.ExePath, StringComparison.OrdinalIgnoreCase)).ToList();

    // Nur die Prozesse, die beim Lesen schon liefen
    public static List<ProcessSample> Running(ProgramUsage program)
    {
        var known = program.Processes.Select(process => (process.Id, process.Started)).ToHashSet();
        return ProcessReader.Read().Where(process => known.Contains((process.Id, process.Started)) && process.Path == program.Path).ToList();
    }
}
