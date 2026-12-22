using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct PropertyKey(Guid format, uint id)
{
    public Guid Format = format;
    public uint Id = id;

    public static readonly PropertyKey AppId = new(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
    public static readonly PropertyKey DeviceName = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
    public static readonly PropertyKey LinkTarget = new(new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), 2);
}

[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct PropVariant
{
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(8)] public nint Pointer;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeSize
{
    public int Width, Height;
}

[StructLayout(LayoutKind.Sequential)]
internal struct AppBarData
{
    public int Size;
    public nint Window;
    public uint Callback;
    public uint Edge;
    public Rect Rect;
    public nint Parameter;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct FileOperation
{
    public nint Window;
    public uint Function;
    public string From;
    public string? To;
    public ushort Flags;
    [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
    public nint Mappings;
    public string? Title;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct ShellExecuteInfo
{
    public int Size;
    public uint Mask;
    public nint Window;
    public string? Verb;
    public string? File;
    public string? Parameters;
    public string? Directory;
    public int Show;
    public nint Instance;
    public nint IdList;
    public string? Class;
    public nint ClassKey;
    public uint HotKey;
    public nint Icon;
    public nint Process;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct FileInfoData
{
    public nint Icon;
    public int IconIndex;
    public uint Attributes;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
    public string DisplayName;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
    public string TypeName;
}

[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem
{
    void BindToHandler(nint context, in Guid handler, in Guid type, [MarshalAs(UnmanagedType.Interface)] out object result);
    void GetParent(out IShellItem parent);
    void GetDisplayName(uint kind, out nint name);
    void GetAttributes(uint mask, out uint attributes);
    void Compare(IShellItem other, uint hint, out int order);
}

[ComImport, Guid("7E9FB0D3-919F-4307-AB2E-9B1860310C93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem2
{
    void BindToHandler(nint context, in Guid handler, in Guid type, [MarshalAs(UnmanagedType.Interface)] out object result);
    void GetParent(out IShellItem parent);
    void GetDisplayName(uint kind, out nint name);
    void GetAttributes(uint mask, out uint attributes);
    void Compare(IShellItem other, uint hint, out int order);
    void GetPropertyStore(uint flags, in Guid type, out nint store);
    void GetPropertyStoreWithCreateObject(uint flags, nint factory, in Guid type, out nint store);
    void GetPropertyStoreForKeys(nint keys, uint count, uint flags, in Guid type, out nint store);
    void GetPropertyDescriptionList(in PropertyKey key, in Guid type, out nint list);
    void Update(nint context);
    void GetProperty(in PropertyKey key, out PropVariant value);
    void GetCLSID(in PropertyKey key, out Guid value);
    void GetFileTime(in PropertyKey key, out long value);
    void GetInt32(in PropertyKey key, out int value);
    [PreserveSig] int GetString(in PropertyKey key, out nint value);
}

[ComImport, Guid("70629033-E363-4A28-A567-0DB78006E6D7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IEnumShellItems
{
    [PreserveSig] int Next(uint count, [MarshalAs(UnmanagedType.Interface)] out IShellItem? item, out uint fetched);
    [PreserveSig] int Skip(uint count);
    [PreserveSig] int Reset();
    void Clone(out IEnumShellItems copy);
}

[ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItemImageFactory
{
    [PreserveSig] int GetImage(NativeSize size, uint flags, out nint bitmap);
}

[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore
{
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int GetAt(uint index, out PropertyKey key);
    [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
    [PreserveSig] int SetValue(in PropertyKey key, in PropVariant value);
    [PreserveSig] int Commit();
}

[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellLink
{
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, nint findData, uint flags);
    void GetIDList(out nint list);
    void SetIDList(nint list);
    void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
    void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
    void GetHotkey(out ushort key);
    void SetHotkey(ushort key);
    void GetShowCmd(out int command);
    void SetShowCmd(int command);
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
    void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
    void Resolve(nint window, uint flags);
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
}

[ComImport, Guid("00021401-0000-0000-C000-000000000046")]
internal class ShellLink;

[StructLayout(LayoutKind.Sequential)]
internal struct RecycleBinInfo
{
    public int Size;
    public long Bytes, Items;
}

internal static class Shell32
{
    [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)]
    public static extern int SHQueryRecycleBin(string? root, ref RecycleBinInfo info);

    [DllImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", CharSet = CharSet.Unicode)]
    public static extern int SHEmptyRecycleBin(nint owner, string? root, uint flags);

    [DllImport("shell32.dll")]
    public static extern int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, out nint path);

    private const string Dll = "shell32.dll";

    public static readonly Guid AppsFolder = new("1E87508D-89C2-42F0-8A7E-645A0F50CA58");
    public static readonly Guid EnumItems = new("94F60519-2850-4924-AA5A-D15E84868039");
    public const uint NormalDisplay = 0, ParentRelativeParsing = 0x80018001;

    [DllImport(Dll)]
    public static extern int SHGetKnownFolderItem(in Guid folder, uint flags, nint token, in Guid type, [MarshalAs(UnmanagedType.Interface)] out object? item);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern int SHCreateItemFromParsingName(string name, nint context, in Guid type, [MarshalAs(UnmanagedType.Interface)] out object? item);

    [DllImport(Dll)]
    public static extern int SHGetPropertyStoreForWindow(nint window, in Guid type, [MarshalAs(UnmanagedType.Interface)] out object? store);

    [DllImport(Dll)]
    public static extern nint SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern int SHFileOperation(ref FileOperation operation);

    [DllImport(Dll, CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool ShellExecuteEx(ref ShellExecuteInfo info);

    [DllImport(Dll, CharSet = CharSet.Unicode)]
    public static extern nint SHGetFileInfo(string path, uint attributes, ref FileInfoData info, int size, uint flags);

    [DllImport("ole32.dll")]
    public static extern int PropVariantClear(ref PropVariant value);
}
