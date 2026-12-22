using System.Collections.ObjectModel;
using NovaOS.Core.Apps;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Settings;
using NovaOS.Native.Windows;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

public sealed class DockViewModel : ObservableObject, IDisposable
{
    private readonly INovaShell _shell;
    private string? _monitorId;

    public DockViewModel(INovaShell shell, string? monitorId = null)
    {
        _shell = shell;
        _monitorId = monitorId;
        shell.Windows.Changed += Refresh;
        shell.Windows.ActiveChanged += UpdateActive;
        shell.Apps.CatalogChanged += Refresh;
        shell.Settings.Changed += OnSettingsChanged;
        Refresh();
    }

    public ObservableCollection<DockItem> Items { get; } = [];
    public StatusService Status => _shell.Status;
    public NotificationService Notifications => _shell.Notifications;
    public bool IsDragging { get; set; }

    // null = Fenster aller Bildschirme
    public string? MonitorId
    {
        get => _monitorId;
        set
        {
            if (_monitorId == value)
                return;
            _monitorId = value;
            Refresh();
        }
    }

    // true = Fensterliste nötig
    public bool Activate(DockItem item)
    {
        switch (item.Windows.Count)
        {
            case 0:
                Launch(item);
                return false;
            case 1:
                Toggle(item.Windows[0].Handle);
                return false;
            default:
                return true;
        }
    }

    public void Launch(DockItem item)
    {
        if (item.Group.App is { } app)
            _shell.Apps.Launch(app);
        else if (item.Group.ExePath is { } path)
            _shell.Open(path);
    }

    public void Toggle(nint window)
    {
        if (window == _shell.Windows.Active && !WindowActions.IsMinimized(window))
            WindowActions.MinimizeWindow(window);
        else
            WindowActions.Activate(window);
    }

    // Verschieben ohne Speichern
    public void MovePinned(DockItem item, int index)
    {
        var last = Items.Count(other => other.Group.IsPinned) - 1;
        var from = Items.IndexOf(item);
        index = Math.Clamp(index, 0, Math.Max(0, last));
        if (from >= 0 && item.Group.IsPinned && from != index)
            Items.Move(from, index);
    }

    public void SaveOrder(DockItem item)
    {
        IsDragging = false;
        var pinned = _shell.Settings.Current.Dock.Pinned;
        _shell.Settings.Current.Dock.Pinned = DockComposer.Reorder(pinned, item.Key, Items.IndexOf(item));
        Refresh();
    }

    public void Dispose()
    {
        _shell.Windows.Changed -= Refresh;
        _shell.Windows.ActiveChanged -= UpdateActive;
        _shell.Apps.CatalogChanged -= Refresh;
        _shell.Settings.Changed -= OnSettingsChanged;
    }

    private void Refresh()
    {
        if (IsDragging)
            return;
        var windows = _monitorId is null ? _shell.Windows.Windows : _shell.Windows.Windows.Where(window => window.MonitorId == _monitorId).ToList();
        var groups = DockComposer.Compose(_shell.Settings.Current.Dock.Pinned, windows, _shell.Apps.Catalog, Items.Select(item => item.Key).ToArray());
        for (var index = 0; index < groups.Count; index++)
        {
            var group = groups[index];
            var from = index;
            while (from < Items.Count && !Items[from].Key.Equals(group.Key, StringComparison.OrdinalIgnoreCase))
                from++;
            if (from == Items.Count)
            {
                var item = new DockItem(group.Key, _shell.Apps);
                item.Update(group, _shell.Windows.Active);
                Items.Insert(index, item);
                continue;
            }
            if (from != index)
                Items.Move(from, index);
            Items[index].Update(group, _shell.Windows.Active);
        }
        while (Items.Count > groups.Count)
            Items.RemoveAt(Items.Count - 1);
    }

    private void UpdateActive()
    {
        foreach (var item in Items)
            item.UpdateActive(_shell.Windows.Active);
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null || (section is DockSettings && property == nameof(DockSettings.Pinned)))
            Refresh();
    }
}
