using System.Globalization;

namespace NovaOS.Core.Appearance;

public readonly record struct NovaColor(byte R, byte G, byte B, byte A = 255)
{
    public static readonly NovaColor White = new(255, 255, 255);

    public static bool TryParse(string? text, out NovaColor color)
    {
        color = default;
        var hex = text?.Trim().TrimStart('#');
        if (hex is not { Length: 6 } || !uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            return false;
        color = new NovaColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    public static NovaColor Parse(string text) =>
        TryParse(text, out var color) ? color : throw new FormatException(text);

    public NovaColor WithAlpha(double alpha) => this with { A = (byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255) };

    public NovaColor Mix(NovaColor other, double amount) =>
        new(Mix(R, other.R, amount), Mix(G, other.G, amount), Mix(B, other.B, amount), Mix(A, other.A, amount));

    // Kontrast nach WCAG 2
    public double ContrastTo(NovaColor other)
    {
        var (a, b) = (Luminance, other.Luminance);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public override string ToString() => A == 255 ? $"#{R:X2}{G:X2}{B:X2}" : $"#{A:X2}{R:X2}{G:X2}{B:X2}";

    private double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

    private static double Linear(byte value)
    {
        var part = value / 255.0;
        return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }

    private static byte Mix(byte from, byte to, double amount) => (byte)Math.Round(from + (to - from) * amount);
}
