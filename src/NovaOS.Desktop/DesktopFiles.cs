using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using NovaOS.Core.Diagnostics;
using NovaOS.UI.Services;

namespace NovaOS.Desktop;

// Inhalt des eigenen und des öffentlichen Desktop-Ordners
public sealed class DesktopFiles : IDisposable
{
    private readonly AppService _apps;
    private readonly DispatcherTimer _debounce;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly string[] _folders;

    public DesktopFiles(AppService apps, Dispatcher dispatcher)
    {
        _apps = apps;
        _folders = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory }
            .Select(Environment.GetFolderPath)
            .Where(path => path.Length > 0 && Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        _debounce = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(200) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Refresh();
        };
        foreach (var folder in _folders)
            Watch(folder, dispatcher);
        Refresh();
    }

    public ObservableCollection<DesktopItem> Items { get; } = [];
    public string UserFolder => _folders.FirstOrDefault() ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public int IconPixels { get; set; } = 96;

    public event Action? Changed;

    public void Refresh()
    {
        var found = new List<DesktopItem>
        {
            new(DesktopItem.ThisPcPath, DesktopItemKind.ThisPc),
            new(DesktopItem.RecycleBinPath, DesktopItemKind.RecycleBin),
        };
        found.AddRange(_folders.SelectMany(Read)
            .OrderBy(item => item.Kind == DesktopItemKind.Folder ? 0 : 1)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase));

        var known = Items.ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < found.Count; index++)
        {
            if (known.Remove(found[index].Path, out var existing) && existing.Changed == found[index].Changed && existing.Kind == found[index].Kind)
            {
                var from = Items.IndexOf(existing);
                if (from != index)
                    Items.Move(from, index);
                continue;
            }
            if (existing is not null)
                Items.Remove(existing);
            Items.Insert(index, found[index]);
            LoadIcon(found[index]);
        }
        while (Items.Count > found.Count)
            Items.RemoveAt(Items.Count - 1);
        Changed?.Invoke();
    }

    public void ReloadIcons()
    {
        foreach (var item in Items)
            LoadIcon(item);
    }

    // Legt einen Ordner mit freiem Namen an
    public string? CreateFolder(string name)
    {
        try
        {
            var path = Path.Combine(UserFolder, name);
            for (var number = 2; Path.Exists(path); number++)
                path = Path.Combine(UserFolder, $"{name} ({number})");
            Directory.CreateDirectory(path);
            return path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Ordner nicht angelegt", error);
            return null;
        }
    }

    public void Dispose()
    {
        _debounce.Stop();
        foreach (var watcher in _watchers)
            watcher.Dispose();
    }

    private async void LoadIcon(DesktopItem item)
    {
        try
        {
            item.Icon = await _apps.FileIconAsync(item.Path, IconPixels);
        }
        catch (Exception error)
        {
            Log.Error($"Symbol nicht geladen: {item.Path}", error);
        }
    }

    private static List<DesktopItem> Read(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).EnumerateFileSystemInfos()
                .Where(entry => !DesktopItem.IsHidden(entry))
                .Select(entry => new DesktopItem(entry.FullName, entry is DirectoryInfo ? DesktopItemKind.Folder : DesktopItemKind.File)
                {
                    Changed = entry is DirectoryInfo ? default : entry.LastWriteTimeUtc,
                })
                .ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Desktop-Ordner nicht lesbar: {folder}", error);
            return [];
        }
    }

    private void Watch(string folder, Dispatcher dispatcher)
    {
        try
        {
            var watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
            void OnChange(object sender, EventArgs e) => dispatcher.BeginInvoke(() =>
            {
                _debounce.Stop();
                _debounce.Start();
            });
            watcher.Created += OnChange;
            watcher.Deleted += OnChange;
            watcher.Renamed += OnChange;
            watcher.Changed += OnChange;
            watcher.Error += OnChange;
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
        catch (Exception error) when (error is IOException or ArgumentException or PlatformNotSupportedException)
        {
            Log.Error($"Desktop-Ordner nicht überwacht: {folder}", error);
        }
    }
}
