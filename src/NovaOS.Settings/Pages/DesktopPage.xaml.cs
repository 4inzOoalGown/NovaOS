using System.IO;
using System.Windows;
using System.Windows.Media;
using NovaOS.Core.Settings;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Settings.Pages;

public sealed record WallpaperTile(string Wallpaper, string Title, Brush Preview, bool IsCurrent);

public partial class DesktopPage
{
    public DesktopPage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ShowPictures();
        Loaded += (_, _) =>
        {
            if (Model is { } model)
                model.Shell.Settings.Changed += OnSettingsChanged;
            ThemeManager.Changed += ShowPictures;
        };
        Unloaded += (_, _) =>
        {
            if (Model is { } model)
                model.Shell.Settings.Changed -= OnSettingsChanged;
            ThemeManager.Changed -= ShowPictures;
        };
    }

    private SettingsViewModel? Model => DataContext as SettingsViewModel;

    private void OnSettingsChanged(object? section, string? property)
    {
        if (section is null || property == nameof(DesktopSettings.Wallpaper))
            ShowPictures();
    }

    // Mitgelieferte Bilder, dazu das eigene, falls eines gewählt ist
    private void ShowPictures()
    {
        if (Model is not { } model)
            return;
        var current = model.Desktop.Wallpaper;
        var dark = ThemeManager.Current.IsDark;
        var tiles = DesktopSettings.BuiltInWallpapers
            .Select(name => new WallpaperTile(name, Wallpapers.NameOf(name), Wallpapers.Preview(name, dark), name.Equals(current, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (!DesktopSettings.IsBuiltIn(current))
            tiles.Add(new WallpaperTile(current, Path.GetFileNameWithoutExtension(current), Wallpapers.Preview(current, dark), true));
        Gallery.ItemsSource = tiles;
    }

    private void OnWallpaper(object sender, RoutedEventArgs e) => Model!.Desktop.Wallpaper = ((WallpaperTile)((FrameworkElement)sender).DataContext).Wallpaper;

    private void OnResetWidgets(object sender, RoutedEventArgs e) => Model!.Desktop.WidgetPlaces = [];

    private void OnPicture(object sender, RoutedEventArgs e)
    {
        if (Pictures.Choose(Window.GetWindow(this)) is { } path)
            Model!.Desktop.Wallpaper = path;
    }
}
