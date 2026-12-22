using System.Windows.Media;
using NovaOS.Core.Apps;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Windowing;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

// Symbol im Dock
public sealed class DockItem(string key, AppService apps) : ObservableObject
{
    private const int IconPixels = 96;
    private string _name = "";
    private ImageSource? _icon;
    private bool _isActive, _isRunning, _hasMany;
    private AppEntry? _iconOf;

    public string Key { get; } = key;
    public DockGroup Group { get; private set; } = null!;
    public IReadOnlyList<WindowInfo> Windows => Group.Windows;

    public string Name { get => _name; private set => Set(ref _name, value); }
    public ImageSource? Icon { get => _icon; private set => Set(ref _icon, value); }
    public bool IsActive { get => _isActive; private set => Set(ref _isActive, value); }
    public bool IsRunning { get => _isRunning; private set => Set(ref _isRunning, value); }
    public bool HasMany { get => _hasMany; private set => Set(ref _hasMany, value); }

    public void Update(DockGroup group, nint active)
    {
        Group = group;
        Name = group.Name;
        IsRunning = group.Windows.Count > 0;
        HasMany = group.Windows.Count > 1;
        UpdateActive(active);
        LoadIcon();
    }

    public void UpdateActive(nint active) => IsActive = Group.Windows.Any(window => window.Handle == active);

    private async void LoadIcon()
    {
        if (Group.App is { } app)
        {
            if (_iconOf == app)
                return;
            _iconOf = app;
            try
            {
                Icon = await apps.IconAsync(app, IconPixels) ?? WindowIcon();
            }
            catch (OperationCanceledException)
            {
            }
        }
        else if (Icon is null)
        {
            Icon = WindowIcon();
        }
    }

    private ImageSource? WindowIcon() => Group.Windows.Count > 0 ? AppService.WindowIcon(Group.Windows[0].Handle) : null;
}
