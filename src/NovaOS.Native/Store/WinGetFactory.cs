using System.Runtime.InteropServices;
using Microsoft.Management.Deployment;
using NovaOS.Core.Store;
using WinRT;

namespace NovaOS.Native.Store;

// Objekte vom WinGet-Dienst außerhalb des eigenen Prozesses
internal static class WinGetFactory
{
    private const uint LocalServer = 4;
    private static readonly Guid Inspectable = new("AF86E2E0-B12D-4C6A-9C5A-D7AA65101E90");

    public static PackageManager Manager() => Create<PackageManager>("C53A4F16-787E-42A4-B304-29EFFB4BF597");
    public static FindPackagesOptions Find() => Create<FindPackagesOptions>("572DED96-9C60-4526-8F92-EE7D91D38C1A");
    public static CreateCompositePackageCatalogOptions Composite() => Create<CreateCompositePackageCatalogOptions>("526534B8-7E46-47C8-8416-B1685C327D37");
    public static InstallOptions Install() => Create<InstallOptions>("1095F097-EB96-453B-B4E6-1613637F3B14");
    public static UninstallOptions Uninstall() => Create<UninstallOptions>("E1D9A11E-9F85-4D87-9C17-2B93143ADB8D");

    public static PackageMatchFilter Filter(PackageMatchField field, PackageFieldMatchOption option, string value)
    {
        var filter = Create<PackageMatchFilter>("D02C9DAF-99DC-429C-B503-4E504E4AB000");
        (filter.Field, filter.Option, filter.Value) = (field, option, value);
        return filter;
    }

    private static T Create<T>(string id)
    {
        var result = CoCreateInstance(new Guid(id), 0, LocalServer, Inspectable, out var instance);
        if (result < 0)
            throw new StoreUnavailableException($"WinGet antwortet nicht (0x{result:X8})");
        try
        {
            return MarshalInspectable<T>.FromAbi(instance);
        }
        finally
        {
            Marshal.Release(instance);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid classId, nint outer, uint context, in Guid interfaceId, out nint instance);
}
