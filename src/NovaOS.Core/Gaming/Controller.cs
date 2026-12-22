namespace NovaOS.Core.Gaming;

[Flags]
public enum PadButtons : ushort
{
    None = 0, Up = 1, Down = 2, Left = 4, Right = 8, Start = 16, Back = 32, LeftShoulder = 256, RightShoulder = 512, A = 4096, B = 8192, X = 16384, Y = 32768,
}

public enum PadAction { Up, Down, Left, Right, Accept, Cancel, Favorite, Previous, Next }

// Tasten und Stick in Befehle mit Wiederholung übersetzen
public sealed class PadInput
{
    public const short Threshold = 16000;
    private const long FirstRepeat = 420, NextRepeat = 130;

    private static readonly (PadButtons Button, PadAction Action)[] Buttons =
    [
        (PadButtons.A, PadAction.Accept), (PadButtons.B, PadAction.Cancel), (PadButtons.Y, PadAction.Favorite),
        (PadButtons.LeftShoulder, PadAction.Previous), (PadButtons.RightShoulder, PadAction.Next),
    ];

    private PadButtons _held = (PadButtons)0xFFFF;
    private PadAction? _direction;
    private long _repeatAt;

    public List<PadAction> Update(PadButtons buttons, short x, short y, long milliseconds)
    {
        var result = Buttons.Where(item => (buttons & item.Button) != 0 && (_held & item.Button) == 0).Select(item => item.Action).ToList();
        _held = buttons;
        var direction = Direction(buttons, x, y);
        if (direction != _direction)
        {
            _direction = direction;
            _repeatAt = milliseconds + FirstRepeat;
            if (direction is { } first)
                result.Add(first);
        }
        else if (direction is { } again && milliseconds >= _repeatAt)
        {
            _repeatAt = milliseconds + NextRepeat;
            result.Add(again);
        }
        return result;
    }

    // Gehaltene Tasten nach einem Fensterwechsel nicht auslösen
    public void Reset() => (_held, _direction) = ((PadButtons)0xFFFF, null);

    private static PadAction? Direction(PadButtons buttons, int x, int y) =>
        (buttons & PadButtons.Up) != 0 ? PadAction.Up
        : (buttons & PadButtons.Down) != 0 ? PadAction.Down
        : (buttons & PadButtons.Left) != 0 ? PadAction.Left
        : (buttons & PadButtons.Right) != 0 ? PadAction.Right
        : Math.Max(Math.Abs(x), Math.Abs(y)) < Threshold ? null
        : Math.Abs(x) > Math.Abs(y) ? (x > 0 ? PadAction.Right : PadAction.Left)
        : y > 0 ? PadAction.Up : PadAction.Down;
}
