using System.Runtime.InteropServices;

namespace NovaOS.Native.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct BitmapHeader
{
    public int Type, Width, Height, WidthBytes;
    public ushort Planes, BitsPixel;
    public nint Bits;
}

[StructLayout(LayoutKind.Sequential)]
internal struct BitmapInfo
{
    public uint Size;
    public int Width, Height;
    public ushort Planes, BitCount;
    public uint Compression, SizeImage;
    public int XPixels, YPixels;
    public uint Used, Important, Colors;
}

internal static class Gdi32
{
    private const string Dll = "gdi32.dll";

    [DllImport(Dll)] public static extern bool DeleteObject(nint handle);
    [DllImport(Dll, EntryPoint = "GetObjectW")] public static extern int GetObject(nint handle, int size, out BitmapHeader header);
    [DllImport(Dll)] public static extern int GetDIBits(nint context, nint bitmap, uint start, uint lines, byte[] pixels, ref BitmapInfo info, uint usage);
    [DllImport("user32.dll")] public static extern nint GetDC(nint window);
    [DllImport("user32.dll")] public static extern int ReleaseDC(nint window, nint context);
}
