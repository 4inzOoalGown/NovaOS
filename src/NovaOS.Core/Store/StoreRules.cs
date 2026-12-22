namespace NovaOS.Core.Store;

public static class StoreRules
{
    // Teile von Windows und gemeinsam genutzte Laufzeiten
    private static readonly string[] Protected =
    [
        "Microsoft.WindowsStore", "Microsoft.DesktopAppInstaller", "Microsoft.AppInstaller", "Microsoft.StorePurchaseApp", "Microsoft.Services.Store",
        "Microsoft.SecHealthUI", "Microsoft.VCLibs", "Microsoft.VCRedist", "Microsoft.UI.Xaml", "Microsoft.NET.", "Microsoft.DotNet.",
        "Microsoft.WindowsAppRuntime", "Microsoft.WinAppRuntime", "Microsoft.WindowsAppSDK", "MicrosoftCorporationII.WinAppRuntime", "Microsoft.Edge", "Microsoft.DirectX",
        "Microsoft.Winget.Source", "MicrosoftWindows.", "Windows.", "Microsoft.Windows.ShellExperienceHost", "Microsoft.Windows.StartMenuExperienceHost",
    ];

    public static bool IsProtected(string id)
    {
        var name = id.StartsWith(@"MSIX\", StringComparison.OrdinalIgnoreCase) ? id[5..] : id;
        return Protected.Any(start => name.StartsWith(start, StringComparison.OrdinalIgnoreCase)) || name.Equals("Microsoft Edge", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(@"\Microsoft Edge", StringComparison.OrdinalIgnoreCase) || name.EndsWith(@"\Microsoft EdgeWebView", StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanInstall(StorePackage package) => package.Installed is null && package.Source.Length > 0;
    public static bool CanUpdate(StorePackage package) => package is { Installed: not null, HasUpdate: true };
    public static bool CanRemove(StorePackage package) => package.Installed is not null && !IsProtected(package.Id);

    public static bool Can(JobKind kind, StorePackage package) => kind switch
    {
        JobKind.Install => CanInstall(package),
        JobKind.Update => CanUpdate(package),
        _ => CanRemove(package),
    };

    // Nur Webadressen, nichts Ausführbares
    public static string? Link(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) ? uri.AbsoluteUri : null;

    public static IEnumerable<StorePackage> Filter(IEnumerable<StorePackage> packages, string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return packages.Where(package => words.All(word => package.Name.Contains(word, StringComparison.CurrentCultureIgnoreCase)
            || package.Id.Contains(word, StringComparison.OrdinalIgnoreCase) || (package.Publisher?.Contains(word, StringComparison.CurrentCultureIgnoreCase) ?? false)));
    }
}
