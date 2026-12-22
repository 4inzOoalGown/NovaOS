using System.Windows.Interop;
using System.Windows.Threading;
using NovaOS.Core.Windowing;
using NovaOS.Native.Windows;

namespace NovaOS.Desktop;

// Unsichtbares Fenster für Systemmeldungen
public sealed class SystemMessages : IDisposable
{
    private const int DisplayChange = 0x7E, SettingChange = 0x1A;
    private readonly HwndSource _source;
    private readonly HotKeys _hotKeys;
    private readonly DispatcherTimer _debounce;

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
    }

    public event Action<int>? HotKeyPressed;
    public event Action? ScreenChanged;
    public event Action? SystemThemeChanged;

    // false = Kombination belegt
    public bool Register(int id, KeyChord? chord) => _hotKeys.Set(id, chord);

    public void Dispose()
    {
        _debounce.Stop();
        _hotKeys.Dispose();
        _source.Dispose();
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
            case SettingChange when System.Runtime.InteropServices.Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet":
                SystemThemeChanged?.Invoke();
                break;
        }
        return 0;
    }
}
