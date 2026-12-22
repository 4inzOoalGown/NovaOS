using NovaOS.Core.Gaming;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Gaming;

// Erster verbundener Controller über XInput
public sealed class Gamepad
{
    private const long SearchInterval = 3000;

    private uint? _user;
    private long _nextSearch;

    public bool IsConnected => _user is not null;

    // null = kein Controller
    public (PadButtons Buttons, short X, short Y)? Read(long milliseconds)
    {
        try
        {
            if (_user is { } user)
            {
                if (XInput.XInputGetState(user, out var state) == 0)
                    return ((PadButtons)state.Buttons, state.LeftX, state.LeftY);
                _user = null;
            }
            if (milliseconds < _nextSearch)
                return null;
            _nextSearch = milliseconds + SearchInterval;
            for (uint index = 0; index < 4; index++)
                if (XInput.XInputGetState(index, out var state) == 0)
                {
                    _user = index;
                    return ((PadButtons)state.Buttons, state.LeftX, state.LeftY);
                }
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            _nextSearch = long.MaxValue;
        }
        return null;
    }
}
