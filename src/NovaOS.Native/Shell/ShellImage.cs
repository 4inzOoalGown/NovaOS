using NovaOS.Core.Apps;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Shell;

// BGRA, vormultipliziert
public sealed record PixelImage(int Width, int Height, byte[] Pixels);

public static class ShellImage
{
    private const uint BiggerSizeOk = 1, IconOnly = 4;

    public static PixelImage? OfApp(AppEntry app, int size) =>
        Load(app.Source == AppSource.AppsFolder ? $"shell:AppsFolder\\{app.Id}" : app.Id, size, iconOnly: true);

    // Datei oder Ordner, bei Bildern eine Vorschau
    public static PixelImage? OfFile(string path, int size) => Load(path, size, iconOnly: false);

    // Kleines Ersatzsymbol, mit Free freigeben
    public static nint IconHandle(string path)
    {
        var info = new FileInfoData();
        return Shell32.SHGetFileInfo(path, 0, ref info, System.Runtime.InteropServices.Marshal.SizeOf<FileInfoData>(), 0x100) != 0 ? info.Icon : 0;
    }

    public static void Free(nint icon) => User32.DestroyIcon(icon);

    private static PixelImage? Load(string name, int size, bool iconOnly)
    {
        if (Shell32.SHCreateItemFromParsingName(name, 0, typeof(IShellItemImageFactory).GUID, out var item) != 0
            || item is not IShellItemImageFactory factory)
            return null;
        var status = factory.GetImage(new NativeSize { Width = size, Height = size }, BiggerSizeOk | (iconOnly ? IconOnly : 0), out var bitmap);
        System.Runtime.InteropServices.Marshal.ReleaseComObject(factory);
        if (status != 0 || bitmap == 0)
            return null;
        try
        {
            return Read(bitmap);
        }
        finally
        {
            Gdi32.DeleteObject(bitmap);
        }
    }

    private static PixelImage? Read(nint bitmap)
    {
        if (Gdi32.GetObject(bitmap, System.Runtime.InteropServices.Marshal.SizeOf<BitmapHeader>(), out var header) == 0
            || header.Width <= 0 || header.Height == 0)
            return null;
        var height = Math.Abs(header.Height);
        var info = new BitmapInfo
        {
            Size = 40, Width = header.Width, Height = -height, Planes = 1, BitCount = 32,
        };
        var pixels = new byte[header.Width * height * 4];
        var context = Gdi32.GetDC(0);
        var lines = Gdi32.GetDIBits(context, bitmap, 0, (uint)height, pixels, ref info, 0);
        Gdi32.ReleaseDC(0, context);
        if (lines == 0)
            return null;

        if (!pixels.AsSpan().ContainsAnyExcept((byte)0))
            return null;

        // Alte Bitmaps ohne Transparenz
        var hasAlpha = false;
        for (var i = 3; i < pixels.Length && !hasAlpha; i += 4)
            hasAlpha = pixels[i] != 0;
        if (!hasAlpha)
            for (var i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;
        return new PixelImage(header.Width, height, pixels);
    }
}
