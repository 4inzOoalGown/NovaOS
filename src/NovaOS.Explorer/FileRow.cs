using System.Windows.Media;
using NovaOS.Core.Files;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Search;
using NovaOS.UI.Services;

namespace NovaOS.Explorer;

public sealed class FileRow(FileEntry entry, AppService apps, bool isDrive = false, bool showFolder = false) : ObservableObject
{
    private ImageSource? _icon;
    private bool _requested;

    public FileEntry Entry { get; } = entry;
    public bool IsDrive { get; } = isDrive;
    public string Path => Entry.Path;
    public string Name => Entry.Name;
    public bool IsFolder => Entry.IsFolder;
    public string Fallback => IsDrive ? "disk" : IsFolder ? "folder" : "file";
    public string Location { get; } = showFolder ? FileSearch.FolderOf(entry.Path) : "";
    public string Modified => Entry.Modified == default ? "" : Entry.Modified.ToString("g", Texts.Culture);
    public string Size => IsFolder ? "" : FileText.Size(Entry.Size, Texts.Culture);
    public string Type => IsDrive ? Texts.Get("system.disk") : IsFolder ? Texts.Get("search.folder")
        : Entry.Extension.Length > 1 ? Texts.Format("explorer.type", Entry.Extension[1..].ToUpperInvariant()) : Texts.Get("search.file");
    public double Opacity => Entry.IsHidden ? 0.55 : 1;

    public ImageSource? Icon
    {
        get
        {
            if (!_requested)
                Load();
            return _icon;
        }
    }

    private async void Load()
    {
        _requested = true;
        try
        {
            _icon = await apps.FileIconAsync(Path, 96);
            Raise(nameof(Icon));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
