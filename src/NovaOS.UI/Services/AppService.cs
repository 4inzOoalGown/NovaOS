using System.IO;
using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NovaOS.Core.Apps;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Settings;
using NovaOS.Native.Shell;

namespace NovaOS.UI.Services;

// Anwendungen, Symbole, Angeheftetes
public sealed class AppService(SettingsStore settings, LaunchHistory history, Dispatcher dispatcher) : IDisposable
{
    private static readonly TimeSpan ReloadInterval = TimeSpan.FromMinutes(1);
    private static readonly string[] DockSuggestions =
    [
        AppCatalog.ExplorerId, "MSEdge", "Microsoft.WindowsStore_8wekyb3d8bbwe!App", "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App",
        "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel",
    ];
    private static readonly string[] LauncherSuggestions =
    [
        .. DockSuggestions, "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
        "Microsoft.Paint_8wekyb3d8bbwe!App", "Microsoft.Windows.Photos_8wekyb3d8bbwe!App", "Microsoft.ScreenSketch_8wekyb3d8bbwe!App",
        "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App", "com.squirrel.Discord.Discord", "Valve.Steam.Client",
    ];

    private readonly ShellWorker _worker = new();
    private readonly ConcurrentDictionary<(string, int), Task<ImageSource?>> _icons = new();
    private DateTime _loaded;

    public AppCatalog Catalog { get; private set; } = AppCatalog.Empty;
    public LaunchHistory History => history;

    public event Action? CatalogChanged;
    public event Action? Launched;

    public async Task ReloadAsync(bool force = false)
    {
        if (!force && DateTime.UtcNow - _loaded < ReloadInterval)
            return;
        _loaded = DateTime.UtcNow;
        try
        {
            var catalog = await _worker.Run(InstalledApps.Load);
            if (catalog.Apps.SequenceEqual(Catalog.Apps))
                return;
            Catalog = catalog;
            _icons.Clear();
            dispatcher.Invoke(() => CatalogChanged?.Invoke());
        }
        catch (Exception error)
        {
            Log.Error("Anwendungen nicht gelesen", error);
        }
    }

    // Beim ersten Start vorhandene Windows-Programme anheften
    public void PinDefaults()
    {
        var current = settings.Current;
        if (current.Dock.Pinned.Count == 0)
            current.Dock.Pinned = Pins(DockSuggestions, 5);
        if (current.Launcher.Pinned.Count == 0)
            current.Launcher.Pinned = Pins(LauncherSuggestions, 12);
    }

    public Task<ImageSource?> IconAsync(AppEntry app, int pixels) =>
        Cached((app.Id, pixels), () => ToImage(ShellImage.OfApp(app, pixels)) ?? FromPath(app.TargetPath, pixels));

    public Task<ImageSource?> FileIconAsync(string path, int pixels) =>
        Load(() => FromPath(path, pixels));

    // Symbol mit Zwischenspeicher
    public Task<ImageSource?> PathIconAsync(string path, int pixels) =>
        Cached((path, pixels), () => FromPath(path, pixels));

    // Fehlendes nicht behalten, es kann später vorhanden sein
    private async Task<ImageSource?> Cached((string, int) key, Func<ImageSource?> work)
    {
        var task = _icons.GetOrAdd(key, _ => Load(work));
        ImageSource? image = null;
        try
        {
            return image = await task;
        }
        finally
        {
            if (image is null)
                _icons.TryRemove(KeyValuePair.Create(key, task));
        }
    }

    private Task<ImageSource?> Load(Func<ImageSource?> work) => _worker.Run(() =>
    {
        try
        {
            return work();
        }
        catch (Exception error)
        {
            Log.Error("Symbol nicht gelesen", error);
            return null;
        }
    });

    // Symbol eines unbekannten Fensters
    public static ImageSource? WindowIcon(nint window)
    {
        var handle = WindowIcons.HandleOf(window);
        return handle == 0 ? null : FromHandle(handle);
    }

    private static BitmapSource? FromHandle(nint handle)
    {
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or ArgumentException)
        {
            return null;
        }
    }

    public bool Launch(AppEntry app, bool asAdministrator = false)
    {
        if (!ShellActions.Launch(app, asAdministrator))
            return false;
        history.Add(app.Id, DateTime.UtcNow);
        Launched?.Invoke();
        return true;
    }

    public void ClearHistory()
    {
        history.Clear();
        Launched?.Invoke();
    }

    public bool IsPinnedToDock(string id) => Contains(settings.Current.Dock.Pinned, id);

    public bool IsPinnedToLauncher(string id) => PinBoard.Contains(settings.Current.Launcher.Pinned, id);

    public void ToggleDockPin(string id, string name) => settings.Current.Dock.Pinned = Toggle(settings.Current.Dock.Pinned, id, name);

    public void ToggleLauncherPin(string id, string name)
    {
        var pinned = settings.Current.Launcher.Pinned;
        settings.Current.Launcher.Pinned = PinBoard.Contains(pinned, id) ? PinBoard.Remove(pinned, id) : PinBoard.Add(pinned, id, name);
    }

    public void Dispose() => _worker.Dispose();

    private List<PinnedApp> Pins(IEnumerable<string> ids, int count)
    {
        var apps = Catalog.Suggested(ids).ToList();
        if (apps.Count == 0)
            apps = Catalog.Apps.Take(count).ToList();
        return apps.Take(count).Select(app => new PinnedApp(app.Id, app.Name)).ToList();
    }

    private static bool Contains(List<PinnedApp> pinned, string id) =>
        pinned.Any(app => app.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    private static List<PinnedApp> Toggle(List<PinnedApp> pinned, string id, string name) =>
        Contains(pinned, id)
            ? pinned.Where(app => !app.Id.Equals(id, StringComparison.OrdinalIgnoreCase)).ToList()
            : [.. pinned, new PinnedApp(id, name)];

    private static ImageSource? FromPath(string? path, int pixels)
    {
        if (path is null)
            return null;
        if (ToImage(ShellImage.OfFile(path, pixels)) is { } image)
            return image;
        if (!Path.Exists(path) || ShellImage.IconHandle(path) is not (not 0 and var icon))
            return null;
        try
        {
            return FromHandle(icon);
        }
        finally
        {
            ShellImage.Free(icon);
        }
    }

    private static ImageSource? ToImage(PixelImage? image)
    {
        if (image is null)
            return null;
        var bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Pbgra32, null, image.Pixels, image.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }
}
