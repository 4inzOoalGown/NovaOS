using System.Windows;
using System.Windows.Controls;

namespace NovaOS.UI.Controls;

// Einstellung mit Symbol, Titel, Erklärung und Bedienelement
public sealed class SettingRow : ContentControl
{
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title));
    public static readonly DependencyProperty DescriptionProperty = Register(nameof(Description));
    public static readonly DependencyProperty IconProperty = Register(nameof(Icon));

    static SettingRow() => DefaultStyleKeyProperty.OverrideMetadata(typeof(SettingRow), new FrameworkPropertyMetadata(typeof(SettingRow)));

    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    private static DependencyProperty Register(string name) => DependencyProperty.Register(name, typeof(string), typeof(SettingRow));
}
