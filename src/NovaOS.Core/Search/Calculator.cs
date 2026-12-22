using System.Globalization;

namespace NovaOS.Core.Search;

// Rechner in der Suche: + - * / ^ % und Klammern
public static class Calculator
{
    private const int MaxDepth = 50;

    public static bool TryEvaluate(string text, out double result)
    {
        result = 0;
        var parser = new Parser(text);
        try
        {
            result = parser.Run();
        }
        catch (FormatException)
        {
            return false;
        }
        return parser.Operations > 0 && double.IsFinite(result);
    }

    public static string Format(double value, CultureInfo culture)
    {
        var rounded = Math.Round(value, 10);
        if (rounded == 0)
            return "0";
        return Math.Abs(rounded) is >= 1e15 or < 1e-6
            ? value.ToString("G10", culture)
            : rounded.ToString("#,##0.##########", culture);
    }

    private sealed class Parser(string text)
    {
        private int _position;
        private int _depth;

        public int Operations { get; private set; }

        public double Run()
        {
            var value = Sum();
            return Peek() == '\0' ? value : throw new FormatException();
        }

        private char Peek()
        {
            while (_position < text.Length && char.IsWhiteSpace(text[_position]))
                _position++;
            return _position < text.Length ? text[_position] : '\0';
        }

        private bool Take(params ReadOnlySpan<char> options)
        {
            if (!options.Contains(Peek()) || Peek() == '\0')
                return false;
            _position++;
            return true;
        }

        private double Sum()
        {
            var value = Product();
            while (true)
            {
                if (Take('+'))
                    value += Count(Product());
                else if (Take('-', '−'))
                    value -= Count(Product());
                else
                    return value;
            }
        }

        private double Product()
        {
            var value = Unary();
            while (true)
            {
                if (Take('*', '×', '·', 'x'))
                    value *= Count(Unary());
                else if (Take('/', '÷'))
                    value /= Count(Unary());
                else
                    return value;
            }
        }

        private double Unary()
        {
            if (++_depth > MaxDepth)
                throw new FormatException();
            var value = Take('-', '−') ? -Unary() : Take('+') ? Unary() : Power();
            _depth--;
            return value;
        }

        private double Power()
        {
            var value = Operand();
            while (Take('%'))
                value = Count(value) / 100;
            return Take('^') ? Math.Pow(value, Count(Unary())) : value;
        }

        private double Operand()
        {
            if (Take('('))
            {
                if (++_depth > MaxDepth)
                    throw new FormatException();
                var value = Sum();
                _depth--;
                return Take(')') || Peek() == '\0' ? value : throw new FormatException();
            }
            return Number();
        }

        // Komma oder Punkt
        private double Number()
        {
            Peek();
            var start = _position;
            while (_position < text.Length && (char.IsAsciiDigit(text[_position]) || text[_position] is ',' or '.'))
                _position++;
            return double.TryParse(text[start.._position].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new FormatException();
        }

        private double Count(double value)
        {
            Operations++;
            return value;
        }
    }
}
