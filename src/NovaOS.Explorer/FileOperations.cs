using System.Collections.Specialized;
using System.IO;
using System.Windows;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Files;
using NovaOS.Core.Localization;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;

namespace NovaOS.Explorer;

// Dateioperationen über Windows, mit Rückgängig
public sealed class FileOperations : IDisposable
{
    private const string DropEffectFormat = "Preferred DropEffect";
    private readonly ShellWorker _worker = new();
    private readonly CancellationTokenSource _closing = new();

    public FileUndo Undo { get; } = new();
    public nint Owner { get; set; }

    public event Action? Finished;
    public event Action<double?>? Progress;

    public async Task TransferAsync(IReadOnlyList<string> paths, string folder, bool move)
    {
        var planned = paths.Select(path => (From: path, To: Path.Combine(folder, Path.GetFileName(path.TrimEnd('\\'))))).ToList();
        if (planned.Count == 0 || (move && planned.All(pair => Same(pair.From, pair.To))))
            return;
        if (planned.Any(pair => Directory.Exists(pair.From) && IsInside(folder, pair.From) && !Same(Path.GetDirectoryName(pair.From) ?? "", folder)))
        {
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("explorer.inside"));
            return;
        }
        var before = planned.Select(pair => pair.To).Where(Path.Exists).ToHashSet(StringComparer.OrdinalIgnoreCase);
        await _worker.Run(() => move ? ShellActions.Move(Owner, paths, folder) : ShellActions.Copy(Owner, paths, folder));
        var done = FileUndo.Created(planned, before, Path.Exists);
        Undo.Add(new FileStep(move ? FileAction.Move : FileAction.Create, move ? done.Where(pair => !Path.Exists(pair.From)).ToList() : done));
        Finished?.Invoke();
    }

    public async Task RecycleAsync(IReadOnlyList<string> paths)
    {
        await _worker.Run(() => ShellActions.Recycle(Owner, paths));
        Finished?.Invoke();
    }

    public async Task RenameAsync(string path, string name)
    {
        var target = Path.Combine(Path.GetDirectoryName(path)!, name);
        if (path == target)
            return;
        if (!FileText.IsValidName(name) || (Path.Exists(target) && !Same(path, target)))
        {
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get(FileText.IsValidName(name) ? "explorer.exists" : "explorer.badname"));
            return;
        }
        if (await _worker.Run(() => ShellActions.Rename(Owner, path, name)))
            Undo.Add(new FileStep(FileAction.Rename, [(path, target)]));
        Finished?.Invoke();
    }

    public string? CreateFolder(string folder)
    {
        try
        {
            var path = FileText.FreePath(folder, Texts.Get("desktop.newfolder.name"));
            Directory.CreateDirectory(path);
            Undo.Add(new FileStep(FileAction.Create, [("", path)]));
            Finished?.Invoke();
            return path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Failed(error);
            return null;
        }
    }

    public Task PackAsync(IReadOnlyList<string> paths, string folder) => ZipAsync((progress, cancel) =>
        ZipTool.Pack(paths, folder, (paths.Count == 1 ? Path.GetFileNameWithoutExtension(paths[0]) : Path.GetFileName(folder.TrimEnd('\\'))) is { Length: > 0 } name ? name + ".zip" : "Archiv.zip", progress, cancel));

    public Task UnpackAsync(string path, string folder) => ZipAsync((progress, cancel) => ZipTool.Unpack(path, folder, progress, cancel));

    public async Task UndoAsync()
    {
        if (Undo.Take() is not { } step)
            return;
        var missed = 0;
        foreach (var (from, to) in step.Paths.Reverse())
        {
            if (!Path.Exists(to) || (step.Action != FileAction.Create && Path.Exists(from) && !Same(from, to)))
            {
                missed++;
                continue;
            }
            var done = await _worker.Run(() => step.Action switch
            {
                FileAction.Create => ShellActions.Recycle(Owner, [to], ask: false),
                FileAction.Rename => ShellActions.Rename(Owner, to, Path.GetFileName(from)),
                _ => ShellActions.Move(Owner, [to], Path.GetDirectoryName(from)!),
            });
            missed += done ? 0 : 1;
        }
        if (missed > 0)
            NovaDialog.Inform(Texts.Get("explorer.undo"), Texts.Format("explorer.undo.missed", missed));
        Finished?.Invoke();
    }

    public static void ToClipboard(IReadOnlyList<string> paths, bool cut)
    {
        var list = new StringCollection();
        list.AddRange(paths.ToArray());
        var data = new DataObject();
        data.SetFileDropList(list);
        data.SetData(DropEffectFormat, new MemoryStream(BitConverter.GetBytes((int)(cut ? DragDropEffects.Move : DragDropEffects.Copy))));
        Clipboard.SetDataObject(data, copy: true);
    }

    public async Task PasteAsync(string folder)
    {
        if (!Clipboard.ContainsFileDropList())
            return;
        var files = Clipboard.GetFileDropList().Cast<string>().ToArray();
        var move = Clipboard.GetDataObject()?.GetData(DropEffectFormat) is MemoryStream { Length: >= 4 } stream
            && (BitConverter.ToInt32(stream.ToArray()) & (int)DragDropEffects.Move) != 0;
        await TransferAsync(files, folder, move);
        if (move && files.All(file => !Path.Exists(file)))
            Clipboard.Clear();
    }

    public void Dispose()
    {
        _closing.Cancel();
        _worker.Dispose();
    }

    private async Task ZipAsync(Func<IProgress<double>, CancellationToken, string> work)
    {
        var progress = new Progress<double>(value => Progress?.Invoke(value));
        try
        {
            var created = await Task.Run(() => work(progress, _closing.Token));
            Undo.Add(new FileStep(FileAction.Create, [("", created)]));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            Failed(error);
        }
        Progress?.Invoke(null);
        Finished?.Invoke();
    }

    private static void Failed(Exception error)
    {
        Log.Error("Dateioperation fehlgeschlagen", error);
        NovaDialog.Inform(Texts.Get("backup.failed"), error is InvalidDataException ? Texts.Get("explorer.badzip") : error.Message);
    }

    private static bool Same(string one, string two) => one.TrimEnd('\\').Equals(two.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static bool IsInside(string folder, string parent) =>
        (folder.TrimEnd('\\') + "\\").StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
}
