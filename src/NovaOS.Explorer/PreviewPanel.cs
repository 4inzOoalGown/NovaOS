using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovaOS.Core.Appearance;
using NovaOS.Core.Localization;
using NovaOS.UI.Services;

namespace NovaOS.Explorer;

// Vorschau für Bilder und Texte
public sealed class PreviewPanel : ScrollViewer
{
    private const int MaxText = 32 << 10;
    private readonly AppService _apps;
    private readonly Image _picture = new() { MaxHeight = 320, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new(0, 0, 0, 14) };
    private readonly TextBlock _name = new() { TextWrapping = TextWrapping.Wrap }, _facts = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 6, 0, 14) };
    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, FontFamily = new("Cascadia Mono, Consolas"), FontSize = 12 };
    private string? _path;

    public PreviewPanel(AppService apps)
    {
        _apps = apps;
        Padding = new Thickness(14);
        Focusable = false;
        _name.SetResourceReference(StyleProperty, "Nova.Subtitle");
        _facts.SetResourceReference(StyleProperty, "Nova.Caption");
        _text.SetResourceReference(TextBlock.ForegroundProperty, "Nova.Text");
        Content = new StackPanel { Children = { _picture, _name, _facts, _text } };
    }

    public string Text => _text.Text;

    public async void Show(FileRow? row)
    {
        _path = row?.Path;
        (_picture.Source, _text.Text) = (null, "");
        _name.Text = row?.Name ?? Texts.Get("explorer.preview.none");
        _facts.Text = row is null ? "" : string.Join("\n", new[] { row.Type, row.Size, row.Modified }.Where(text => text.Length > 0));
        if (row is null)
            return;
        var path = row.Path;
        var (picture, text) = await Task.Run(() => row.IsFolder ? (null, null) : (DesignFile.IsPicture(path) ? Load(path) : null, ReadText(path)));
        var icon = picture is null ? await _apps.FileIconAsync(path, 96) : null;
        if (_path != path)
            return;
        _picture.Source = picture ?? icon;
        _text.Text = text ?? "";
    }

    private static ImageSource? Load(string path)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 640;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // null = kein Text
    public static string? ReadText(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[MaxText];
            var length = file.ReadAtLeast(buffer, MaxText, throwOnEndOfStream: false);
            var bytes = buffer.AsSpan(0, length);
            var wide = bytes.StartsWith<byte>([0xFF, 0xFE]) || bytes.StartsWith<byte>([0xFE, 0xFF]);
            if (length == 0 || (!wide && bytes.Contains((byte)0)))
                return null;
            using var reader = new StreamReader(new MemoryStream(buffer, 0, length), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd() + (length == MaxText ? "\n…" : "");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
