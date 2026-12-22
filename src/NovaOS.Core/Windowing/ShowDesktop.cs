namespace NovaOS.Core.Windowing;

// Desktop anzeigen und zurück
public static class ShowDesktop
{
    // refused = nicht minimierbare Fenster
    public static bool ShouldRestore(IReadOnlyList<WindowInfo> windows, IReadOnlyCollection<nint> hidden, IReadOnlyCollection<nint>? refused = null) =>
        hidden.Count > 0
        && windows.All(window => window.IsMinimized || refused?.Contains(window.Handle) == true)
        && windows.Any(window => window.IsMinimized && hidden.Contains(window.Handle));

    public static List<nint> ToMinimize(IReadOnlyList<WindowInfo> windows) =>
        windows.Where(window => !window.IsMinimized).Select(window => window.Handle).ToList();

    // Unterstes Fenster zuerst
    public static List<nint> ToRestore(IReadOnlyList<WindowInfo> windows, IReadOnlyList<nint> hidden)
    {
        var open = windows.Select(window => window.Handle).ToHashSet();
        return hidden.Where(open.Contains).Reverse().ToList();
    }
}
