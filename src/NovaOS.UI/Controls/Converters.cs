using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace NovaOS.UI.Controls;

// Auswahlfelder: Wert entspricht dem Parameter
public sealed class EqualsConverter : IValueConverter
{
    public static readonly EqualsConverter Instance = new();

    public object Convert(object? value, Type type, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase);

    public object ConvertBack(object? value, Type type, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is null)
            return Binding.DoNothing;
        return type.IsEnum ? Enum.Parse(type, parameter.ToString()!) : type == typeof(int) ? int.Parse(parameter.ToString()!, CultureInfo.InvariantCulture) : parameter;
    }
}

// Parameter "!" kehrt um
public sealed class VisibleConverter : IValueConverter
{
    public static readonly VisibleConverter Instance = new();

    public object Convert(object? value, Type type, object? parameter, CultureInfo culture)
    {
        var visible = value switch
        {
            null => false,
            bool flag => flag,
            string text => text.Length > 0,
            int number => number != 0,
            _ => true,
        };
        return visible != (parameter as string == "!") ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type type, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
