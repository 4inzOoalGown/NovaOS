using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using NovaOS.Core.Diagnostics;
using NovaOS.Core.Localization;
using NovaOS.UI.Controls;

namespace NovaOS.UI.Services;

// Zwischenablage, die ein anderes Programm gerade belegen kann
public static class NovaClipboard
{
    private const string DropEffectFormat = "Preferred DropEffect";

    public static bool HasFiles => Try(Clipboard.ContainsFileDropList, out var found) && found;

    public static bool SetText(string text) => Inform(Try(() =>
    {
        Clipboard.SetDataObject(text, copy: true);
        return true;
    }, out _));

    public static bool SetFiles(IReadOnlyList<string> paths, bool cut)
    {
        var list = new StringCollection();
        list.AddRange(paths.ToArray());
        var data = new DataObject();
        data.SetFileDropList(list);
        data.SetData(DropEffectFormat, new MemoryStream(BitConverter.GetBytes((int)(cut ? DragDropEffects.Move : DragDropEffects.Copy))));
        return Inform(Try(() =>
        {
            Clipboard.SetDataObject(data, copy: true);
            return true;
        }, out _));
    }

    // Leer = keine Dateien oder belegt
    public static (string[] Files, bool Move) Files()
    {
        var read = Try(() =>
        {
            if (!Clipboard.ContainsFileDropList())
                return (Array.Empty<string>(), false);
            var files = Clipboard.GetFileDropList().Cast<string>().ToArray();
            var move = Clipboard.GetDataObject()?.GetData(DropEffectFormat) is MemoryStream { Length: >= 4 } stream
                && (BitConverter.ToInt32(stream.ToArray()) & (int)DragDropEffects.Move) != 0;
            return (files, move);
        }, out var result);
        return Inform(read) ? result : ([], false);
    }

    public static void Clear() => Try(() =>
    {
        Clipboard.Clear();
        return true;
    }, out _);

    private static bool Inform(bool done)
    {
        if (!done)
            NovaDialog.Inform(Texts.Get("clipboard.busy"), Texts.Get("clipboard.busy.info"));
        return done;
    }

    private static bool Try<T>(Func<T> action, out T? result)
    {
        try
        {
            result = action();
            return true;
        }
        catch (ExternalException error)
        {
            Log.Error("Zwischenablage nicht verfügbar", error);
            result = default;
            return false;
        }
    }
}
