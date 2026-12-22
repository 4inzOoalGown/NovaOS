using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Files;
using NovaOS.Core.Localization;
using NovaOS.Core.Settings;
using NovaOS.Core.Setup;
using NovaOS.Native.Setup;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;
using NovaOS.UI.Theming;

namespace NovaOS.Installer;

// Führt durch Installation, Änderung, Reparatur und Entfernen
public partial class SetupWindow
{
    private static readonly string[] Way = ["start", "scope", "preview", "work", "done"];
    private readonly SetupEngine _engine;
    private readonly SetupOptions _options;
    private readonly Installation? _installed;
    private string _page = "start", _folder;
    private bool _removing, _working, _succeeded, _ready;
    private CancellationTokenSource? _cancel;

    public SetupWindow(SetupEngine engine, SetupOptions options)
    {
        (_engine, _options, _installed) = (engine, options, engine.Installed);
        InitializeComponent();
        var plan = engine.Suggest();
        _folder = _installed is null && options.Folder is { } wanted ? wanted : plan.Folder;
        DesktopLink.IsChecked = options.DesktopLink ?? plan.DesktopLink;
        Autostart.IsChecked = options.Autostart ?? plan.Autostart;
        DeleteData.IsChecked = options.DeleteData;
        FillModules(options.Profile is { } profile ? SetupProfiles.ModulesOf(profile) : plan.Modules);
        Loaded += async (_, _) => await CheckAsync();
        ShowPage(options.Action == SetupAction.Uninstall ? "remove" : "start");
    }

    private IReadOnlySet<NovaModule> Chosen => Modules.Children.OfType<CheckBox>().Where(box => box.IsChecked == true).Select(box => (NovaModule)box.Tag).ToHashSet();

    private string RemoveFolder => _options.Folder ?? _installed?.Folder ?? "";

    private void ShowPage(string page)
    {
        _page = page;
        foreach (FrameworkElement element in Pages.Children)
            element.Visibility = Seen((string)element.Tag == page);
        _removing = page == "remove" || (_removing && page is "work" or "done" && _removing);
        Heading.Text = Texts.Get(page switch
        {
            "start" => _installed is null ? "setup.title" : "setup.title.installed",
            "scope" => "setup.scope",
            "preview" => "setup.preview",
            "work" => _removing ? "setup.removing" : "setup.installing",
            "remove" => "restore.remove",
            _ => !_succeeded ? "setup.failed" : _removing ? "setup.removed" : "setup.done",
        });
        Step.Text = _removing ? "NovaOS Setup" : Texts.Format("welcome.step", Array.IndexOf(Way, page) + 1, Way.Length);
        NextButton.Content = Texts.Get(page switch
        {
            "preview" => _installed is null ? "setup.install" : "setup.apply",
            "remove" => "restore.remove.button",
            "done" => _succeeded ? _removing ? "setup.close" : "setup.start" : "setup.retry",
            _ => "common.next",
        });
        NextButton.Visibility = Seen(page != "work");
        BackButton.Visibility = Seen(page is "scope" or "preview" || (page == "remove" && _options.Action != SetupAction.Uninstall));
        RemoveButton.Visibility = Seen(page == "start" && _installed is not null);
        CloseButton.Visibility = Seen(page != "done" || !_removing || !_succeeded);
        CloseButton.Content = Texts.Get(page == "done" ? "setup.close" : "common.cancel");
        CloseButton.IsEnabled = page != "work" || !_removing;
        LogButton.Visibility = Seen(!_succeeded);
        if (page == "preview")
            FillPreview();
        if (page == "remove")
            FillRemoval();
        UpdateNext();
        Scroll.ScrollToTop();
        Motion.Enter(Pages, y: 8);
    }

    private static Visibility Seen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void UpdateNext()
    {
        var chosen = Chosen;
        var usable = NovaModules.IsUsable(chosen.ToList());
        ModuleProblem.Visibility = Seen(!usable);
        var folder = _engine.CheckFolder(_folder);
        FolderRow.Description = folder == FolderProblem.None ? _folder : $"{_folder}\n{Texts.Get($"setup.folder.{folder.ToString().ToLowerInvariant()}")}";
        FolderButton.Visibility = Seen(_installed is null);
        NextButton.IsEnabled = _page switch
        {
            "start" => _ready,
            "scope" => usable && folder == FolderProblem.None,
            _ => true,
        };
        var profile = SetupProfiles.Match(chosen);
        foreach (var choice in Profiles.Children.OfType<RadioButton>())
            choice.IsChecked = (string)choice.Tag == profile.ToString();
        ProfileInfo.Text = Texts.Get($"setup.profile.{profile.ToString().ToLowerInvariant()}.info");
    }

    // Prüfungen
    private async Task CheckAsync()
    {
        _ready = false;
        UpdateNext();
        Intro.Text = _installed is null ? Texts.Get("setup.intro") : Texts.Format("setup.intro.installed", _installed.Version, _installed.Folder);
        Checks.Children.Clear();
        Checks.Children.Add(new SettingRow { Icon = "search", Title = Texts.Get("setup.check"), Description = Texts.Get("setup.check.info") });
        var folder = _folder;
        var checks = await Task.Run(() => _engine.Check(folder));
        Checks.Children.Clear();
        foreach (var check in checks)
        {
            var level = new TextBlock { Text = Texts.Get($"setup.level.{check.Level.ToString().ToLowerInvariant()}"), VerticalAlignment = VerticalAlignment.Center };
            level.SetResourceReference(StyleProperty, "Nova.Body");
            level.SetResourceReference(TextBlock.ForegroundProperty, check.Level switch { CheckLevel.Good => "Nova.Success", CheckLevel.Hint => "Nova.Warning", _ => "Nova.Error" });
            Checks.Children.Add(new SettingRow
            {
                Icon = check.Name switch { "windows" => "window", "processor" => "cpu", "space" => "disk", "package" => "download", "rights" => "shield", _ => "info" },
                Title = Texts.Get($"setup.check.{check.Name}"),
                Description = Texts.Format(check.Text, check.Values.Select(value => value is long bytes ? FileText.Size(bytes, Texts.Culture) : value).ToArray()),
                Content = level,
            });
        }
        PackageButton.Visibility = Seen(checks.Any(check => check is { Name: "package", Level: CheckLevel.Problem }));
        _ready = checks.All(check => check.Level != CheckLevel.Problem);
        UpdateNext();
    }

    private async void OnPackage(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Texts.Get("setup.package.choose") };
        if (dialog.ShowDialog(this) != true)
            return;
        _engine.Source = Path.TrimEndingDirectorySeparator(dialog.FolderName);
        await CheckAsync();
    }

    // Umfang
    private void FillModules(IReadOnlySet<NovaModule> chosen)
    {
        foreach (var module in NovaModules.All)
        {
            var title = ModuleInfo.Title(module);
            var text = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            var (name, info) = (new TextBlock { Text = title }, new TextBlock { Text = NovaModules.IsRequired(module) ? $"{ModuleInfo.Description(module)}. {Texts.Get("modules.required")}." : ModuleInfo.Description(module), TextWrapping = TextWrapping.Wrap });
            name.SetResourceReference(StyleProperty, "Nova.Body");
            info.SetResourceReference(StyleProperty, "Nova.Caption");
            text.Children.Add(name);
            text.Children.Add(info);
            var box = new CheckBox { Content = text, Tag = module, IsChecked = NovaModules.IsRequired(module) || chosen.Contains(module), IsEnabled = !NovaModules.IsRequired(module), Margin = new Thickness(0, 7, 0, 7), VerticalAlignment = VerticalAlignment.Top };
            AutomationProperties.SetName(box, title);
            AutomationProperties.SetHelpText(box, info.Text);
            box.Click += (_, _) => UpdateNext();
            Modules.Children.Add(box);
        }
    }

    private void OnProfile(object sender, RoutedEventArgs e)
    {
        var profile = Enum.Parse<SetupProfile>((string)((RadioButton)sender).Tag);
        if (profile != SetupProfile.Custom)
        {
            var modules = SetupProfiles.ModulesOf(profile);
            foreach (var box in Modules.Children.OfType<CheckBox>())
                box.IsChecked = modules.Contains((NovaModule)box.Tag);
        }
        UpdateNext();
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Texts.Get("setup.folder") };
        if (dialog.ShowDialog(this) != true)
            return;
        var chosen = Path.TrimEndingDirectorySeparator(dialog.FolderName);
        _folder = _engine.CheckFolder(chosen) == FolderProblem.Occupied ? Path.Combine(chosen, "NovaOS") : chosen;
        UpdateNext();
    }

    // Vorschau
    private void FillPreview()
    {
        var package = _engine.Package;
        var chosen = Chosen;
        var off = NovaModules.All.Where(module => !chosen.Contains(module)).Select(ModuleInfo.Title).ToList();
        Preview.Children.Clear();
        if (InstalledNova.Same(_engine.Source, _folder))
            Add(Preview, "folder", "setup.preview.files", Texts.Get("setup.preview.files.same"));
        else
            Add(Preview, "folder", "setup.preview.files", Texts.Format(_installed is null ? "setup.preview.files.info" : "setup.preview.files.update", package?.Files.Count ?? 0, FileText.Size(package?.Size ?? 0, Texts.Culture), _folder));
        Add(Preview, "tile", "page.modules", off.Count == 0 ? Texts.Get("setup.preview.modules.all") : Texts.Format("setup.preview.modules.off", string.Join(", ", off)));
        Add(Preview, "apps", "setup.preview.links", Texts.Get(DesktopLink.IsChecked == true ? "setup.preview.links.both" : "setup.preview.links.start"));
        Add(Preview, "power", "setup.preview.autostart", Texts.Get(Autostart.IsChecked == true ? "setup.preview.autostart.on" : "setup.preview.autostart.off"));
        Add(Preview, "info", "setup.preview.entry", Texts.Get("setup.preview.entry.info"));
        if (_engine.HasSettings)
            Add(Preview, "backup", "setup.preview.settings", Texts.Get("setup.preview.settings.info"));
        Add(Preview, "shield", "setup.preview.untouched", Texts.Get("setup.preview.untouched.info"));
    }

    private void FillRemoval()
    {
        Removal.Children.Clear();
        Add(Removal, "backup", "setup.remove.windows", Texts.Get("setup.remove.windows.info"));
        Add(Removal, "folder", "setup.preview.files", Texts.Format("setup.remove.files.info", RemoveFolder));
        Add(Removal, "apps", "setup.remove.kept", Texts.Get("setup.remove.kept.info"));
    }

    private static void Add(Panel panel, string icon, string title, string text) =>
        panel.Children.Add(new SettingRow { Icon = icon, Title = Texts.Get(title), Description = text });

    // Ausführen
    private async Task InstallAsync()
    {
        var plan = new SetupPlan(_folder, Chosen, DesktopLink.IsChecked == true, Autostart.IsChecked == true);
        await RunAsync(async progress =>
        {
            await _engine.InstallAsync(plan, progress, _cancel!.Token);
            return Texts.Get(_installed is null ? "setup.done.info" : "setup.done.changed");
        });
    }

    private async Task RemoveAsync() => await RunAsync(async progress =>
    {
        var folder = RemoveFolder;
        var deleteData = DeleteData.IsChecked == true;
        WorkText.Text = Texts.Get("setup.step.undo");
        if (!await _engine.RestoreWindowsAsync(folder))
        {
            if (!NovaDialog.Confirm(Texts.Get("setup.undo.failed"), Texts.Get("setup.undo.failed.info"), Texts.Get("setup.undo.continue")))
                throw new OperationCanceledException();
            deleteData = false;
        }
        await _engine.RemoveAsync(folder, deleteData, progress);
        return Texts.Get(deleteData ? "setup.removed.all" : "setup.removed.info");
    });

    private async Task RunAsync(Func<IProgress<SetupProgress>, Task<string>> action)
    {
        ShowPage("work");
        Bar.Value = 0;
        WorkFile.Text = " ";
        WorkText.Text = Texts.Get("setup.step.check");
        _working = true;
        using var cancel = _cancel = new CancellationTokenSource();
        try
        {
            Result.Text = await action(new Progress<SetupProgress>(ShowProgress));
            _succeeded = true;
        }
        catch (OperationCanceledException)
        {
            _succeeded = false;
            Result.Text = Texts.Get(_removing ? "setup.remove.cancelled" : "setup.cancelled");
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or SetupException or COMException or Win32Exception or System.Security.SecurityException)
        {
            Log.Error("Setup fehlgeschlagen", error);
            _succeeded = false;
            Result.Text = Texts.Format(_removing ? "setup.remove.error" : "setup.error", error is InvalidDataException ? Texts.Get("setup.check.package.bad") : error.Message);
        }
        _working = false;
        _cancel = null;
        ResultIcon.Kind = _succeeded ? "check" : "info";
        ResultIcon.SetResourceReference(ForegroundProperty, _succeeded ? "Nova.Success" : "Nova.Warning");
        ShowPage("done");
    }

    private void ShowProgress(SetupProgress progress)
    {
        if (!_working)
            return;
        var (from, to) = progress.Step switch
        {
            SetupStep.Check => (0, 0.15),
            SetupStep.Copy => (0.15, 0.85),
            SetupStep.Replace => (0.85, 0.97),
            SetupStep.Register => (0.97, 1),
            _ => (0.0, 1.0),
        };
        Bar.Value = from + (to - from) * Math.Clamp(progress.Share, 0, 1);
        WorkText.Text = Texts.Get($"setup.step.{progress.Step.ToString().ToLowerInvariant()}");
        WorkFile.Text = progress.File ?? " ";
        if (!_removing)
            CloseButton.IsEnabled = progress.Step is SetupStep.Check or SetupStep.Copy;
    }

    private async void OnNext(object sender, RoutedEventArgs e)
    {
        switch (_page)
        {
            case "start":
                ShowPage("scope");
                break;
            case "scope":
                ShowPage("preview");
                break;
            case "preview":
                await InstallAsync();
                break;
            case "remove":
                await RemoveAsync();
                break;
            case "done" when !_succeeded:
                ShowPage(_removing ? "remove" : "preview");
                break;
            case "done":
                if (!_removing && !ShellActions.Open(Path.Combine(_folder, Package.Program)))
                    NovaDialog.Inform(Texts.Get("shell.openfailed"), _folder);
                Close();
                break;
        }
    }

    private void OnBack(object sender, RoutedEventArgs e) => ShowPage(_page == "preview" ? "scope" : "start");

    private void OnRemove(object sender, RoutedEventArgs e) => ShowPage("remove");

    private void OnLog(object sender, RoutedEventArgs e) => ShellActions.Open(App.LogPath);

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (_working)
            _cancel?.Cancel();
        else
            Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = _working;
        base.OnClosing(e);
    }
}
