using System.Windows.Interop;
using System.Windows.Threading;
using NovaOS.Core.Windowing;
using NovaOS.Native.Hardware;
using NovaOS.Native.Windows;

namespace NovaOS.Desktop;

// Unsichtbares Fenster für Systemmeldungen
public sealed class SystemMessages : IDisposable
{
    private const int DisplayChange = 0x7E, SettingChange = 0x1A, ColorChange = 0x15, ThemeChange = 0x31A, HighContrast = 0x43;
    private readonly HwndSource _source;
    private readonly HotKeys _hotKeys;
    private readonly DispatcherTimer _debounce, _themeDebounce;
    private IDisposable? _textSize;

    public SystemMessages()
    {
        _source = new HwndSource(new HwndSourceParameters("NovaOS Meldungen") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(OnMessage);
        WindowPlacement.HideFromSwitcher(_source.Handle, activatable: false);
        _hotKeys = new HotKeys(_source.Handle);
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            ScreenChanged?.Invoke();
        };
        _themeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _themeDebounce.Tick += (_, _) =>
        {
            _themeDebounce.Stop();
            SystemThemeChanged?.Invoke();
        };
        SessionLock.Watch(_source.Handle);
    }

    public nint Handle => _source.Handle;

    public event Action<int>? HotKeyPressed;
    public event Action? ScreenChanged;
    public event Action? SystemThemeChanged;
    public event Action<bool>? SessionLocked;

    // false = Kombination belegt
    public bool Register(int id, KeyChord? chord) => _hotKeys.Set(id, chord);

    public void Dispose()
    {
        _debounce.Stop();
        _themeDebounce.Stop();
        _textSize?.Dispose();
        SessionLock.Unwatch(_source.Handle);
        _hotKeys.Dispose();
        _source.Dispose();
    }

    // Lädt WinRT, deshalb erst nach dem Start
    public void WatchTextSize() => _textSize ??= SystemFacts.WatchTextScale(() => _source.Dispatcher.BeginInvoke(RefreshTheme));

    private void RefreshTheme()
    {
        _themeDebounce.Stop();
        _themeDebounce.Start();
    }

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        switch (message)
        {
            case HotKeys.Message:
                HotKeyPressed?.Invoke((int)wParam);
                handled = true;
                break;
            case DisplayChange:
            case SettingChange when wParam == 0x2F:
                _debounce.Stop();
                _debounce.Start();
                break;
            case ColorChange:
            case ThemeChange:
            case SettingChange when wParam == HighContrast || System.Runtime.InteropServices.Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet":
                RefreshTheme();
                break;
            case SessionLock.Message when SessionLock.IsLocked((int)wParam) is { } locked:
                SessionLocked?.Invoke(locked);
                break;
        }
        return 0;
    }
}
