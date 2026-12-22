using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using NovaOS.Core.Localization;

namespace NovaOS.UI.Controls;

public sealed class Localizer : INotifyPropertyChanged
{
    public static readonly Localizer Instance = new();

    private Localizer() => Texts.Changed += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Texts.Get(key);
}

// Übersetzter Text in XAML: {ui:T dock.pin}
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")]
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider provider) =>
        new Binding($"[{Key}]") { Source = Localizer.Instance, Mode = BindingMode.OneWay }.ProvideValue(provider);
}
