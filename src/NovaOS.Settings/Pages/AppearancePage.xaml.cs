using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using NovaOS.Core.Appearance;
using NovaOS.Core.Localization;
using NovaOS.Core.Mvvm;
using NovaOS.Core.Settings;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Settings.Pages;

// Kachel in der Galerie der Designs
public sealed class DesignTile(Design design, string title, bool isOwn) : ObservableObject
{
    private bool _isCurrent;

    public Design Design { get; } = design;
    public string Title { get; } = title;
    public bool IsOwn { get; } = isOwn;
    public Brush Preview { get; } = Wallpapers.Preview(design.Wallpaper, design.Theme != NovaTheme.Light);
    public Brush Bar { get; } = ThemeManager.ToBrush(Palette.Create(design.Theme != NovaTheme.Light, NovaColor.Parse(design.Accent)).Surface.WithAlpha(0.86));
    public Brush Accent { get; } = ThemeManager.ToBrush(NovaColor.Parse(design.Accent));
    public bool IsCurrent { get => _isCurrent; set => Set(ref _isCurrent, value); }
}

public partial class AppearancePage
{
    private static readonly string[] Accents = ["#8B5CF6", "#6366F1", "#3B82F6", "#22D3EE", "#10B981", "#F59E0B", "#F43F5E"];
    private List<DesignTile> _tiles = [];

    public AppearancePage()
    {
        InitializeComponent();
        Colors.ItemsSource = Accents;
        DataContextChanged += (_, _) =>
        {
            Custom.Text = Model?.Appearance.Accent ?? "";
            ShowDesigns();
        };
        Loaded += (_, _) =>
        {
            if (Model is { } model)
                model.Shell.Settings.Changed += OnSettingsChanged;
        };
        Unloaded += (_, _) =>
        {
            if (Model is { } model)
                model.Shell.Settings.Changed -= OnSettingsChanged;
        };
    }

    private SettingsViewModel? Model => DataContext as SettingsViewModel;

    private void OnColor(object sender, RoutedEventArgs e) => Custom.Text = (string)((FrameworkElement)sender).DataContext;

    private void OnCustom(object sender, TextChangedEventArgs e)
    {
        if (Model is { } model && NovaColor.TryParse(Custom.Text, out var color))
            model.Appearance.Accent = color.ToString();
    }

    private void ShowDesigns()
    {
        if (Model is not { } model)
            return;
        _tiles = Design.BuiltIn.Select(design => new DesignTile(design, Texts.Get($"design.{design.Name}"), isOwn: false))
            .Concat(Try(() => model.Shell.Designs.List(), []).Select(design => new DesignTile(design, design.Name, isOwn: true)))
            .ToList();
        Gallery.ItemsSource = _tiles;
        MarkCurrent();
    }

    private void MarkCurrent()
    {
        if (Model is not { } model)
            return;
        foreach (var tile in _tiles)
            tile.IsCurrent = tile.Design.Matches(model.Shell.Settings.Current);
    }

    private void OnSettingsChanged(object? section, string? property)
    {
        if (Model is { } model && (section is null || property == nameof(AppearanceSettings.Accent)) && !Custom.IsKeyboardFocused)
            Custom.Text = model.Appearance.Accent;
        if (section is null or AppearanceSettings or DesktopSettings)
            MarkCurrent();
    }

    private void OnDesign(object sender, RoutedEventArgs e)
    {
        var tile = (DesignTile)((FrameworkElement)sender).DataContext;
        tile.Design.ApplyTo(Model!.Shell.Settings.Current);
        Custom.Text = tile.Design.Accent;
    }

    private void OnDesignMenu(object sender, ContextMenuEventArgs e)
    {
        var owner = (FrameworkElement)sender;
        var tile = (DesignTile)owner.DataContext;
        var menu = owner.ContextMenu!;
        menu.Items.Clear();
        menu.Add("external", Texts.Get("design.export"), () => Export(tile));
        if (tile.IsOwn)
            menu.Add("trash", Texts.Get("design.delete"), () =>
            {
                var desktop = Model!.Shell.Settings.Current.Desktop;
                Try(() => Model.Shell.Designs.Delete(tile.Design.Name, [desktop.Wallpaper, .. desktop.Wallpapers.Values]));
                ShowDesigns();
            });
    }

    private void OnSaveDesign(object sender, RoutedEventArgs e)
    {
        if (NovaDialog.Ask(Texts.Get("design.save"), Texts.Get("design.name"), Texts.Get("common.save")) is not { } name || Design.CleanName(name) is not { } clean)
            return;
        Try(() => Model!.Shell.Designs.Save(Design.From(Model.Shell.Settings.Current, clean)));
        ShowDesigns();
    }

    private void OnImportDesign(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = Texts.Get("design.import"), Filter = $"{Texts.Get("design.files")}|*{DesignFile.Extension}" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;
        try
        {
            var design = Model!.Shell.Designs.Import(dialog.FileName);
            ShowDesigns();
            design.ApplyTo(Model.Shell.Settings.Current);
            Custom.Text = design.Accent;
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            NovaDialog.Inform(Texts.Get("backup.failed"), Texts.Get("design.invalid"));
        }
    }

    private void Export(DesignTile tile)
    {
        var dialog = new SaveFileDialog
        {
            Title = Texts.Get("design.export"),
            Filter = $"{Texts.Get("design.files")}|*{DesignFile.Extension}",
            FileName = tile.Title + DesignFile.Extension,
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            Try(() => Model!.Shell.Designs.Export(tile.Design with { Name = tile.Title }, dialog.FileName));
    }

    private static void Try(Action action) => Try<object?>(() =>
    {
        action();
        return null;
    }, null);

    private static T Try<T>(Func<T> action, T fallback)
    {
        try
        {
            return action();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            NovaDialog.Inform(Texts.Get("backup.failed"), error.Message);
            return fallback;
        }
    }
}
