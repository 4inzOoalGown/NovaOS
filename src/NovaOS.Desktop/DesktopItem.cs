using System.IO;
using System.Windows.Media;
using NovaOS.Core.Layout;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;

namespace NovaOS.Desktop;

public enum DesktopItemKind { File, Folder, ThisPc, RecycleBin }

public sealed class DesktopItem(string path, DesktopItemKind kind) : ObservableObject
{
    public const string ThisPcPath = "shell:MyComputerFolder", RecycleBinPath = "shell:RecycleBinFolder";
    private static readonly string[] HiddenExtensions = [".lnk", ".url"];

    private ImageSource? _icon;
    private double _x, _y;
    private bool _isRenaming;

    public string Path { get; } = path;
    public DesktopItemKind Kind { get; } = kind;
    public bool IsFile => Kind is DesktopItemKind.File or DesktopItemKind.Folder;

    public string Name => Kind switch
    {
        DesktopItemKind.ThisPc => Texts.Get("desktop.thispc"),
        DesktopItemKind.RecycleBin => Texts.Get("desktop.recyclebin"),
        DesktopItemKind.File when HiddenExtensions.Contains(Extension, StringComparer.OrdinalIgnoreCase) => System.IO.Path.GetFileNameWithoutExtension(Path),
        _ => System.IO.Path.GetFileName(Path),
    };

    public string Extension => System.IO.Path.GetExtension(Path);
    public DateTime Changed { get; init; }
    public GridCell Cell { get; set; }
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }
    public double X { get => _x; set => Set(ref _x, value); }
    public double Y { get => _y; set => Set(ref _y, value); }
    public bool IsRenaming { get => _isRenaming; set => Set(ref _isRenaming, value); }

    // Dateiname mit ausgeblendeter Endung
    public string FileNameFor(string name) => Name == System.IO.Path.GetFileName(Path) ? name : name + Extension;

    public void RefreshName() => Raise(nameof(Name));

    public static bool IsHidden(FileSystemInfo entry) =>
        (entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;
}
