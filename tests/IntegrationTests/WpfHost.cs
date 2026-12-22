using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NovaOS.Core.Settings;
using NovaOS.UI.Theming;
using Xunit.Sdk;
using Xunit.v3;

[assembly: Parallelization(Mode = ParallelMode.None)]

namespace NovaOS.IntegrationTests;

// Ein gemeinsamer Oberflächen-Thread für alle Tests
public static class WpfHost
{
    private static readonly Lazy<Dispatcher> Ui = new(Start);

    public static bool IsWine { get; } =
        NativeLibrary.TryLoad("ntdll.dll", out var module) && NativeLibrary.TryGetExport(module, "wine_get_version", out _);

    public static void Run(Action action) => Ui.Value.Invoke(action);

    public static Task Run(Func<Task> action) => Ui.Value.InvokeAsync(action).Task.Unwrap();

    public static async Task<bool> Until(Func<bool> condition, int milliseconds = 8000)
    {
        for (var watch = Stopwatch.StartNew(); watch.ElapsedMilliseconds < milliseconds; await Task.Delay(50))
            if (condition())
                return true;
        return condition();
    }

    public static IEnumerable<T> FindVisualChildren<T>(this DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
                yield return match;
            foreach (var deeper in child.FindVisualChildren<T>())
                yield return deeper;
        }
    }

    private static Dispatcher Start()
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/NovaOS.UI;component/Themes/NovaUI.xaml", UriKind.Relative) });
            ThemeManager.Apply(new AppearanceSettings());
            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.Result;
    }
}
