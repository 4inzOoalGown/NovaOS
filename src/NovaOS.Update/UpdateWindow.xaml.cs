using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NovaOS.Core.Files;
using NovaOS.Core.Localization;
using NovaOS.Core.Updates;
using NovaOS.Native.Shell;
using NovaOS.UI.Controls;
using NovaOS.UI.Services;

namespace NovaOS.Update;

public sealed record HistoryRow(string Title, string Time, string Outcome)
{
    public override string ToString() => $"{Title}, {Time}, {Outcome}";
}

public partial class UpdateWindow
{
    private const string Available = "available", HistoryId = "history", Control = "control", Nova = "nova";
    private const int HistoryLength = 100;
    private static readonly (string Id, string Icon)[] Pages = [(Available, "download"), (HistoryId, "clock"), (Control, "settings"), (Nova, "info")];
    private static readonly int[] QualityDays = [0, 3, 7, 14, 30], FeatureDays = [0, 30, 90, 180, 365];
    private static readonly ActiveHours UsualHours = new(8, 23);

    private readonly INovaShell _shell;
    private UpdateChoice _draft;
    private ActiveHours _hours = UsualHours;
    private string? _novaPage;
    private bool _busy, _closed;

    public UpdateWindow(INovaShell shell)
    {
        _shell = shell;
        _draft = Updates.Choice;
        InitializeComponent();
        foreach (var (id, icon) in Pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new NovaIcon { Kind = icon, Margin = new(0, 0, 14, 0) });
            row.Children.Add(new TextBlock { Text = Texts.Get($"update.{id}"), VerticalAlignment = VerticalAlignment.Center });
            var item = new ListBoxItem { Content = row, Tag = id };
            AutomationProperties.SetName(item, Texts.Get($"update.{id}"));
            Navigation.Items.Add(item);
        }
        AddDays(Quality, "Quality", QualityDays, days => _draft with { QualityDays = days });
        AddDays(Feature, "Feature", FeatureDays, days => _draft with { FeatureDays = days });
        NovaRow.Description = Texts.Format("update.nova.installed", UpdateService.Version);
        Updates.PlanChanged += ShowPlan;
        _shell.System.Changes.Changed += OnRules;
        Closed += (_, _) =>
        {
            _closed = true;
            Updates.PlanChanged -= ShowPlan;
            _shell.System.Changes.Changed -= OnRules;
        };
        ShowPage(null);
        ShowPlan();
        ShowChoice();
        ShowItems();
        _ = ShowStatusAsync();
    }

    private UpdateService Updates => _shell.Updates;

    public void ShowPage(string? id)
    {
        var index = Array.FindIndex(Pages, page => page.Id == id);
        if (index >= 0 || Navigation.SelectedIndex < 0)
            Navigation.SelectedIndex = Math.Max(0, index);
    }

    private void OnPage(object sender, SelectionChangedEventArgs e)
    {
        var page = (Navigation.SelectedItem as ListBoxItem)?.Tag as string;
        AvailablePage.Visibility = Show(page == Available);
        HistoryPage.Visibility = Show(page == HistoryId);
        ControlPage.Visibility = Show(page == Control);
        NovaPage.Visibility = Show(page == Nova);
        if (page == HistoryId)
            _ = ShowHistoryAsync();
    }

    // Verfügbare Updates
    private async Task ShowStatusAsync()
    {
        try
        {
            var status = await Updates.Source.StatusAsync();
            if (_closed)
                return;
            RestartCard.Visibility = Show(status.NeedsRestart);
            RestartText.Text = Texts.Get("update.restart.needed");
            if (!_busy)
                Status.Text = status.LastSearch is { } time ? Texts.Format("update.last", Time(time)) : Texts.Get("update.last.unknown");
        }
        catch (UpdateException error)
        {
            if (!_closed && !_busy)
                Status.Text = Reason(error);
        }
    }

    private async void OnSearch(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;
        _busy = true;
        SearchButton.IsEnabled = false;
        Busy.Visibility = Visibility.Visible;
        Status.Text = Texts.Get("update.searching");
        string? failure = null;
        try
        {
            await Updates.SearchAsync();
        }
        catch (UpdateException error)
        {
            failure = Reason(error);
        }
        _busy = false;
        if (_closed)
            return;
        SearchButton.IsEnabled = true;
        Busy.Visibility = Visibility.Collapsed;
        ShowItems();
        await ShowStatusAsync();
        if (failure is not null)
            Status.Text = failure;
    }

    private void ShowItems()
    {
        Items.Children.Clear();
        if (Updates.Found is not { } found)
        {
            Items.Children.Add(Text("update.none.yet"));
            return;
        }
        if (found.Count == 0)
            Items.Children.Add(Text("update.none"));
        foreach (var group in found.GroupBy(GroupOf).OrderBy(group => group.Key))
        {
            var heading = Text($"update.group.{group.Key.ToString().ToLowerInvariant()}");
            heading.SetResourceReference(StyleProperty, "Nova.Subtitle");
            heading.Margin = new Thickness(2, Items.Children.Count == 0 ? 0 : 14, 0, 8);
            Items.Children.Add(heading);
            foreach (var item in group.OrderBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase))
                Items.Children.Add(Row(item));
        }
    }

    private enum Group { Security, Regular, Drivers, Optional }

    private static Group GroupOf(UpdateItem item) => item.Kind switch
    {
        UpdateKind.Security => Group.Security,
        UpdateKind.Driver => Group.Drivers,
        _ => item.IsOptional ? Group.Optional : Group.Regular,
    };

    private SettingRow Row(UpdateItem item)
    {
        string?[] facts =
        [
            Texts.Get($"update.kind.{item.Kind.ToString().ToLowerInvariant()}"),
            item.IsOptional ? Texts.Get("update.optional") : null, item.Maker, item.Article, item.Severity is null ? null : Texts.Format("update.severity", item.Severity),
            item.Size > 0 ? Texts.Format("update.size", FileText.Size(item.Size, Texts.Culture)) : null,
            item.IsDownloaded ? Texts.Get("update.downloaded") : null, item.NeedsRestart ? Texts.Get("update.needsrestart") : null,
        ];
        var row = new SettingRow
        {
            Icon = item.Kind switch { UpdateKind.Security or UpdateKind.Definition => "shield", UpdateKind.Driver => "cpu", UpdateKind.Feature => "window", _ => "download" },
            Title = item.Title, Description = string.Join("  ·  ", facts.Where(fact => !string.IsNullOrEmpty(fact))), ToolTip = item.Description,
        };
        if (Uri.TryCreate(item.Link, UriKind.Absolute, out var link) && link.Scheme is "http" or "https")
        {
            var more = new Button { Content = Texts.Get("update.more") };
            AutomationProperties.SetName(more, $"{Texts.Get("update.more")}: {item.Title}");
            more.Click += (_, _) => _shell.Open(link.AbsoluteUri);
            row.Content = more;
        }
        return row;
    }

    private void OnInstall(object sender, RoutedEventArgs e) => _shell.Open("ms-settings:windowsupdate");

    // Verlauf
    private async Task ShowHistoryAsync()
    {
        HistoryText.Text = Texts.Get("update.history.loading");
        try
        {
            var records = await Updates.Source.HistoryAsync(HistoryLength);
            if (_closed)
                return;
            History.ItemsSource = records.Select(record => new HistoryRow(record.Title, Time(record.Time),
                Texts.Get($"update.outcome.{(record.IsRemoval && record.Outcome == UpdateOutcome.Installed ? "removed" : record.Outcome.ToString().ToLowerInvariant())}")
                    + (record.Outcome is UpdateOutcome.Failed && record.Code != 0 ? $"  0x{record.Code:X8}" : ""))).ToList();
            HistoryText.Text = records.Count == 0 ? Texts.Get("update.history.empty") : Texts.Format("update.history.count", records.Count);
        }
        catch (UpdateException error)
        {
            if (!_closed)
                HistoryText.Text = Reason(error);
        }
    }

    private void OnHistoryWindows(object sender, RoutedEventArgs e) => _shell.Open("ms-settings:windowsupdate-history");

    // Regeln
    private void AddDays(Panel panel, string group, int[] days, Func<int, UpdateChoice> change)
    {
        foreach (var count in days)
        {
            var choice = new RadioButton { Content = count == 0 ? Texts.Get("update.days.none") : Texts.Format("update.days", count), GroupName = group, Tag = count, Padding = new Thickness(9, 7, 9, 7) };
            choice.SetResourceReference(StyleProperty, "Nova.Segment");
            choice.Click += (_, _) => Draft(change(count));
            panel.Children.Add(choice);
        }
    }

    private void Draft(UpdateChoice choice)
    {
        _draft = choice;
        ShowChoice();
    }

    private void OnRules()
    {
        _draft = Updates.Choice;
        ShowChoice();
    }

    private void ShowChoice()
    {
        foreach (var choice in Quality.Children.OfType<RadioButton>())
            choice.IsChecked = (int)choice.Tag == _draft.QualityDays;
        foreach (var choice in Feature.Children.OfType<RadioButton>())
            choice.IsChecked = (int)choice.Tag == _draft.FeatureDays;
        Drivers.IsChecked = _draft.NoDrivers;
        Notify.IsChecked = _draft.Notify;
        HoursOn.IsChecked = _draft.Hours is not null;
        _hours = _draft.Hours ?? _hours;
        (HoursStart.Text, HoursEnd.Text) = (Hour(_hours.Start), Hour(_hours.End));
        HoursStart.Opacity = HoursEnd.Opacity = _draft.Hours is null ? 0.55 : 1;
        HoursRow.Description = Texts.Format("update.hours.info", UpdateRules.MaxHours);
        var until = UpdateRules.PausedUntil(_draft, Today);
        PauseRow.Description = until is { } end ? Texts.Format("update.pause.until", end.ToString("d", Texts.Culture)) : Texts.Format("update.pause.info", UpdateRules.PauseDays);
        PauseButton.Content = Texts.Get(until is null ? "update.pause.start" : "update.pause.stop");
        var changed = UpdateRules.Difference(Updates.Choice, _draft).Count > 0;
        ApplyButton.IsEnabled = DiscardButton.IsEnabled = changed;
        UndoButton.IsEnabled = Updates.OwnRules.Count > 0;
        ForeignCard.Visibility = Show(Updates.HasForeignRules);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    private void OnPause(object sender, RoutedEventArgs e) =>
        Draft(_draft with { PausedSince = UpdateRules.PausedUntil(_draft, Today) is null ? Today : null });

    private void OnSwitch(object sender, RoutedEventArgs e) =>
        Draft(_draft with { NoDrivers = Drivers.IsChecked == true, Notify = Notify.IsChecked == true, Hours = HoursOn.IsChecked == true ? _hours : null });

    private void OnHour(object sender, RoutedEventArgs e)
    {
        var next = (string)((Button)sender).Tag switch
        {
            "start-" => _hours with { Start = (_hours.Start + 23) % 24 },
            "start+" => _hours with { Start = (_hours.Start + 1) % 24 },
            "end-" => _hours with { End = (_hours.End + 23) % 24 },
            _ => _hours with { End = (_hours.End + 1) % 24 },
        };
        if (!UpdateRules.IsValid(next))
            return;
        _hours = next;
        Draft(_draft with { Hours = _draft.Hours is null ? null : next });
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        Updates.Choose(_draft);
        OnRules();
    }

    private void OnDiscard(object sender, RoutedEventArgs e) => OnRules();

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        Updates.Undo();
        OnRules();
    }

    private void OnWindows(object sender, RoutedEventArgs e) => _shell.Open("ms-settings:windowsupdate-options");

    // Neustart
    private void ShowPlan()
    {
        PlanRow.Description = Updates.Plan.Time is { } time ? Texts.Format("update.plan.set", time.ToString("g", Texts.Culture)) : Texts.Get("update.plan.info");
        PlanButton.Content = Texts.Get(Updates.Plan.Time is null ? "update.plan.button" : "update.plan.remove");
        PlanTime.IsEnabled = Updates.Plan.Time is null;
    }

    private void OnPlan(object sender, RoutedEventArgs e)
    {
        if (Updates.Plan.Time is not null)
            Updates.PlanRestart(null);
        else if (TimeOnly.TryParseExact(PlanTime.Text.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            Updates.PlanRestart(RestartPlan.Next(time, DateTime.Now));
        else
            PlanRow.Description = Texts.Get("update.plan.invalid");
    }

    private void OnPlanLink(object sender, RoutedEventArgs e)
    {
        ShowPage(Control);
        PlanRow.BringIntoView();
    }

    private void OnRestart(object sender, RoutedEventArgs e) => _shell.Power(PowerAction.Restart);

    // Eigene Versionen
    private async void OnNova(object sender, RoutedEventArgs e)
    {
        NovaButton.IsEnabled = false;
        var (result, release) = await Updates.CheckNovaAsync();
        if (_closed)
            return;
        NovaButton.IsEnabled = true;
        NovaCard.Visibility = Visibility.Visible;
        NovaText.Text = Texts.Format($"update.nova.{result.ToString().ToLowerInvariant()}", release?.Version ?? "");
        _novaPage = release?.Page;
        NovaOpen.Visibility = Show(result == ReleaseCheck.Newer);
    }

    private void OnNovaOpen(object sender, RoutedEventArgs e)
    {
        if (_novaPage is not null)
            _shell.Open(_novaPage);
    }

    private static string Reason(UpdateException error) => Texts.Format(UpdateKinds.Reason(error.Code), $"0x{error.Code:X8}");

    private static string Time(DateTime utc) => utc == default ? "–" : utc.ToLocalTime().ToString("g", Texts.Culture);

    private static string Hour(int hour) => new TimeOnly(hour, 0).ToString("t", Texts.Culture);

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static TextBlock Text(string key)
    {
        var text = new TextBlock { Text = Texts.Get(key), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.None, Margin = new Thickness(2, 4, 0, 8) };
        text.SetResourceReference(StyleProperty, "Nova.Body");
        return text;
    }
}
