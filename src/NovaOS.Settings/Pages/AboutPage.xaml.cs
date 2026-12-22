using System.Reflection;
using NovaOS.Core.Localization;

namespace NovaOS.Settings.Pages;

public partial class AboutPage
{
    public AboutPage()
    {
        InitializeComponent();
        var version = typeof(AboutPage).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];
        Loaded += (_, _) => Version.Text = Texts.Format("about.version", version);
    }
}
