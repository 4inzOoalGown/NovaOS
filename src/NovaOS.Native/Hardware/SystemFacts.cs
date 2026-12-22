using System.Runtime.InteropServices;
using Microsoft.Win32;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Hardware;

// Angaben für die Systemseite, null = nicht verfügbar
public static class SystemFacts
{
    private const string WindowsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    // ProductName nennt auch unter Windows 11 noch Windows 10
    public static string WindowsVersion()
    {
        using var key = Registry.LocalMachine.OpenSubKey(WindowsKey);
        var build = Environment.OSVersion.Version.Build;
        var edition = key?.GetValue("ProductName") as string ?? "Windows";
        if (build >= 22000)
            edition = edition.Replace("Windows 10", "Windows 11");
        var release = key?.GetValue("DisplayVersion") as string;
        var revision = key?.GetValue("UBR") is int number ? $".{number}" : "";
        return $"{edition}{(release is null ? "" : " " + release)} (Build {build}{revision})";
    }

    public static string? Processor()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        return (key?.GetValue("ProcessorNameString") as string)?.Trim();
    }

    public static IReadOnlyList<string> GraphicsCards()
    {
        var result = new List<string>();
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        for (uint index = 0; User32.EnumDisplayDevices(null, index, ref device, 0); index++)
            if (!string.IsNullOrWhiteSpace(device.Description) && !result.Contains(device.Description))
                result.Add(device.Description);
        return result;
    }

    // Textgröße aus den Windows-Einstellungen, 1 = normal
    public static double TextScale()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
        return key?.GetValue("TextScaleFactor") is int percent and >= 100 and <= 225 ? percent / 100.0 : 1;
    }

    // null = von Windows nicht angeboten
    public static IDisposable? WatchTextScale(Action changed)
    {
        try
        {
            return new TextScaleWatch(changed);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private sealed class TextScaleWatch : IDisposable
    {
        private readonly global::Windows.UI.ViewManagement.UISettings _settings = new();
        private readonly Action _changed;

        public TextScaleWatch(Action changed)
        {
            _changed = changed;
            _settings.TextScaleFactorChanged += OnChanged;
        }

        public void Dispose() => _settings.TextScaleFactorChanged -= OnChanged;

        private void OnChanged(global::Windows.UI.ViewManagement.UISettings settings, object value) => _changed();
    }

    // Helles Windows-Design für Anwendungen
    public static bool PrefersLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
    }
}
