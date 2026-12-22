using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NovaOS.Core.Apps;
using NovaOS.Core.Diagnostics;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

// Öffnen, Starten, Dateioperationen
public static class ShellActions
{
    private const int CancelledByUser = 1223;
    private const uint FileMove = 1, FileCopy = 2, FileDelete = 3, FileRename = 4;
    private const ushort MultipleTargets = 0x1, RenameOnCollision = 0x8, NoConfirmation = 0x10, AllowUndo = 0x40, WarnBeforeDeleting = 0x4000;

    public static bool Launch(AppEntry app, bool asAdministrator = false)
    {
        if (asAdministrator && app.TargetPath is not null)
            return Open(app.TargetPath, "runas");
        return Open(app.Source == AppSource.AppsFolder ? $"shell:AppsFolder\\{app.Id}" : app.Id, asAdministrator ? "runas" : null);
    }

    public static bool Open(string target, string? verb = null, string? arguments = null)
    {
        try
        {
            var start = new ProcessStartInfo(target) { UseShellExecute = true, Arguments = arguments ?? "" };
            if (verb is not null)
                start.Verb = verb;
            if (Path.IsPathFullyQualified(target) && Path.GetDirectoryName(target) is { Length: > 0 } folder && Directory.Exists(folder))
                start.WorkingDirectory = folder;
            using var process = Process.Start(start);
            return true;
        }
        catch (Win32Exception error) when (error.NativeErrorCode == CancelledByUser)
        {
            return true;
        }
        catch (Exception error) when (error is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            Log.Error($"Nicht geöffnet: {target}", error);
            return false;
        }
    }

    public static bool Reveal(string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });
            return true;
        }
        catch (Win32Exception error)
        {
            Log.Error($"Speicherort nicht geöffnet: {path}", error);
            return false;
        }
    }

    public static void ShowProperties(string path)
    {
        var info = new ShellExecuteInfo { Mask = 0xC, Verb = "properties", File = path, Show = 5 };
        info.Size = Marshal.SizeOf(info);
        if (!Shell32.ShellExecuteEx(ref info))
            Log.Error($"Eigenschaften nicht geöffnet: {path}");
    }

    // Dateioperationen über Windows
    public static bool Recycle(nint owner, IReadOnlyCollection<string> paths, bool ask = true) =>
        Run(owner, FileDelete, paths, null, ask ? WarnBeforeDeleting : (ushort)(NoConfirmation | WarnBeforeDeleting));

    public static bool Copy(nint owner, IReadOnlyCollection<string> paths, string folder) =>
        Run(owner, FileCopy, paths, folder, AreIn(paths, folder) ? RenameOnCollision : (ushort)0);

    public static bool Move(nint owner, IReadOnlyCollection<string> paths, string folder) =>
        AreIn(paths, folder) || Run(owner, FileMove, paths, paths.Count == 1 ? folder
            : string.Join('\0', paths.Select(path => Path.Combine(folder, Path.GetFileName(path.TrimEnd('\\'))))), paths.Count == 1 ? (ushort)0 : MultipleTargets);

    public static bool Rename(nint owner, string path, string name) =>
        Run(owner, FileRename, [path], Path.Combine(Path.GetDirectoryName(path)!, name));

    private static bool AreIn(IReadOnlyCollection<string> paths, string folder) => paths.Count > 0 && paths.All(path =>
        string.Equals(Path.GetDirectoryName(path)?.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

    private static bool Run(nint owner, uint function, IReadOnlyCollection<string> paths, string? target, ushort flags = 0)
    {
        if (paths.Count == 0)
            return false;
        var operation = new FileOperation
        {
            Window = owner,
            Function = function,
            From = string.Join('\0', paths) + "\0",
            To = target is null ? null : target + "\0",
            Flags = (ushort)(AllowUndo | flags),
        };
        var status = Shell32.SHFileOperation(ref operation);
        if (status != 0 && !operation.Aborted)
            Log.Error($"Dateioperation {function} fehlgeschlagen, Code {status}");
        return status == 0 && !operation.Aborted;
    }
}
