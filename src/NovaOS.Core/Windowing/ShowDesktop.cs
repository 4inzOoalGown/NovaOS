namespace NovaOS.Core.Windowing;

// „Desktop anzeigen“: alle Fenster minimieren, beim zweiten Mal zurückholen
public static class ShowDesktop
{
    // Zurückholen nur, wenn seitdem nichts geöffnet wurde
    public static bool ShouldRestore(IReadOnlyList<WindowInfo> windows, IReadOnlyCollection<nint> hidden) =>
        hidden.Count > 0 && windows.All(window => window.IsMinimized) && windows.Any(window => hidden.Contains(window.Handle));

    public static List<nint> ToMinimize(IReadOnlyList<WindowInfo> windows) =>
        windows.Where(window => !window.IsMinimized).Select(window => window.Handle).ToList();

    // Unterstes Fenster zuerst, damit die Reihenfolge erhalten bleibt
    public static List<nint> ToRestore(IReadOnlyList<WindowInfo> windows, IReadOnlyList<nint> hidden)
    {
        var open = windows.Select(window => window.Handle).ToHashSet();
        return hidden.Where(open.Contains).Reverse().ToList();
    }
}
