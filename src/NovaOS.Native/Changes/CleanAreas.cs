using System.Runtime.InteropServices;
using NovaOS.Core.Cleaning;
using NovaOS.Native.Interop;
using NovaOS.Native.Shell;

namespace NovaOS.Native.Changes;

public static class CleanAreas
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public static IReadOnlyList<CleanArea> All { get; } =
    [
        new("temp", [Path.GetTempPath()], TimeSpan.FromHours(24), true),
        new("dumps", [Path.Combine(Local, "CrashDumps")], TimeSpan.FromHours(24), true),
        new("reports", [Path.Combine(Local, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(Local, @"Microsoft\Windows\WER\ReportQueue")], TimeSpan.FromHours(24), true),
        new("shaders", [Path.Combine(Local, "D3DSCache")], TimeSpan.FromHours(24), false),
    ];

    public static IReadOnlyList<string> Personal { get; } =
        [.. FileFinder.UserFolders(), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.Windows), Local];

    // null = nicht abfragbar
    public static (long Bytes, long Items)? RecycleBin()
    {
        var info = new RecycleBinInfo { Size = Marshal.SizeOf<RecycleBinInfo>() };
        return Shell32.SHQueryRecycleBin(null, ref info) == 0 ? (info.Bytes, info.Items) : null;
    }

    public static bool EmptyRecycleBin(nint owner) => Shell32.SHEmptyRecycleBin(owner, null, 7) == 0;
}
