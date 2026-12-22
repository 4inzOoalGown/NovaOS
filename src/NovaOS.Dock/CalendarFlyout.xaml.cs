using System.Windows;
using System.Windows.Input;
using NovaOS.Core.Localization;
using NovaOS.Core.Time;
using NovaOS.UI.Services;

namespace NovaOS.Dock;

public partial class CalendarFlyout
{
    private readonly INovaShell _shell;
    private DateOnly _month;

    public CalendarFlyout(INovaShell shell)
    {
        _shell = shell;
        InitializeComponent();
        DataContext = shell.Status;
        var format = Texts.Culture.DateTimeFormat;
        Weekdays.ItemsSource = Enumerable.Range(0, 7).Select(day => format.AbbreviatedDayNames[((int)format.FirstDayOfWeek + day) % 7]);
        MouseWheel += (_, e) => Show(_month.AddMonths(-Math.Sign(e.Delta)));
        KeyDown += OnKey;
        Show(DateOnly.FromDateTime(DateTime.Today));
    }

    private void Show(DateOnly date)
    {
        _month = new DateOnly(date.Year, date.Month, 1);
        Month.Content = _month.ToString("MMMM yyyy", Texts.Culture);
        Days.ItemsSource = MonthGrid.Build(_month.Year, _month.Month, Texts.Culture.DateTimeFormat.FirstDayOfWeek, DateOnly.FromDateTime(DateTime.Today));
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var months = e.Key switch { Key.PageUp => -1, Key.PageDown => 1, _ => 0 };
        if (months != 0)
            Show(_month.AddMonths(months));
    }

    private void OnNext(object sender, RoutedEventArgs e) => Show(_month.AddMonths(1));

    private void OnPrevious(object sender, RoutedEventArgs e) => Show(_month.AddMonths(-1));

    private void OnToday(object sender, RoutedEventArgs e) => Show(DateOnly.FromDateTime(DateTime.Today));

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        _shell.Open("ms-settings:dateandtime");
        CloseOnce();
    }
}
