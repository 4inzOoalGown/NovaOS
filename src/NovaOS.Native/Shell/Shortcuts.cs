using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

// Verknüpfungen auf Programme
public static class Shortcuts
{
    public static void Create(string link, string program, string description)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        var shortcut = new ShellLink();
        try
        {
            var details = (IShellLink)shortcut;
            details.SetPath(program);
            details.SetWorkingDirectory(Path.GetDirectoryName(program)!);
            details.SetDescription(description);
            details.SetIconLocation(program, 0);
            ((IPersistFile)shortcut).Save(link, true);
        }
        catch (COMException error)
        {
            throw new IOException(error.Message, error);
        }
        finally
        {
            Marshal.ReleaseComObject(shortcut);
        }
    }

    public static bool PointsInto(string link, string folder) => File.Exists(link) && InstalledApps.TargetOf(link) is { } target
        && target.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
