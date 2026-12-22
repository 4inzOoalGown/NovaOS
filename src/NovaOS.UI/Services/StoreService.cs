using NovaOS.Core;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Store;
using NovaOS.Native.Store;

namespace NovaOS.UI.Services;

// Programme suchen, installieren, aktualisieren und entfernen
public sealed class StoreService
{
    private readonly AppService _apps;
    private Task? _refresh;

    public StoreService(AppService apps, NovaPaths paths, IPackageSource? source = null)
    {
        _apps = apps;
        Data = new StoreData(paths.Store);
        Source = source ?? new WinGetSource(Data.HasAccepted);
        Queue = new StoreQueue(Source);
        Queue.Emptied += OnEmptied;
    }

    public StoreData Data { get; }
    public IPackageSource Source { get; }
    public StoreQueue Queue { get; }

    // null = noch nicht gelesen oder WinGet fehlt
    public StoreResult? Installed { get; private set; }
    public bool IsMissing { get; private set; }

    public event Action? Changed;

    public Task RefreshAsync() => _refresh is { IsCompleted: false } ? _refresh : _refresh = ReadAsync();

    private async Task ReadAsync()
    {
        try
        {
            Installed = await Source.InstalledAsync(CancellationToken.None);
            IsMissing = false;
        }
        catch (Exception error)
        {
            Log.Error("Installierte Programme nicht gelesen", error);
            IsMissing = true;
        }
        Changed?.Invoke();
    }

    private async void OnEmptied()
    {
        if (_refresh is { IsCompleted: false } running)
            await running;
        await Task.WhenAll(RefreshAsync(), _apps.ReloadAsync(force: true));
    }
}
