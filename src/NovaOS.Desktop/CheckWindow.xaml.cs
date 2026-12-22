using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.Native.Diagnostics;
using NovaOS.Native.Hardware;
using NovaOS.UI.Controls;

namespace NovaOS.Desktop;

// Selbstprüfung mit Bericht, der auf diesem PC bleibt
public partial class CheckWindow
{
    private readonly ObservableCollection<CheckResult> _results = [];

    public CheckWindow()
    {
        InitializeComponent();
        Results.ItemsSource = _results;
        Summary.Text = Texts.Get("check.running");
        Loaded += OnLoaded;
    }

    public string? Report { get; private set; }

    // Ohne Fenster, Ergebnis nur als Datei
    public static async Task WriteAsync(string path)
    {
        using var source = new HwndSource(new HwndSourceParameters("NovaOS Prüfung") { Width = 0, Height = 0, WindowStyle = 0 });
        var results = await SystemCheck.RunAsync(source.Handle);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, Format(results));
    }

    private static string Format(IReadOnlyCollection<CheckResult> results) =>
        CheckReport.Format(typeof(CheckWindow).Assembly.GetName().Version?.ToString(3) ?? "?", SystemFacts.WindowsVersion(), DateTime.Now, results);

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await SystemCheck.RunAsync(new WindowInteropHelper(this).Handle, new Progress<CheckResult>(_results.Add));
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        Report = Format(_results);
        Summary.Text = CheckReport.Summary(_results);
        SaveButton.IsEnabled = CopyButton.IsEnabled = true;
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Report!);
            Summary.Text = Texts.Get("check.copied");
        }
        catch (ExternalException error)
        {
            Log.Error("Zwischenablage belegt", error);
            NovaDialog.Inform(Texts.Get("check.title"), Texts.Get("check.save.failed"));
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { FileName = "NovaOS-Check.txt", Filter = "Text|*.txt", DefaultExt = ".txt" };
        if (dialog.ShowDialog(this) != true)
            return;
        try
        {
            File.WriteAllText(dialog.FileName, Report);
            Summary.Text = Texts.Format("check.saved", Path.GetFileName(dialog.FileName));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Prüfbericht nicht gespeichert", error);
            NovaDialog.Inform(Texts.Get("check.title"), Texts.Get("check.save.failed"));
        }
    }
}
