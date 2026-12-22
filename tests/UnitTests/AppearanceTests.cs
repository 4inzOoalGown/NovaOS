using NovaOS.Core.Appearance;
using NovaOS.Core.Settings;

namespace NovaOS.UnitTests;

public sealed class AppearanceTests
{
    [Theory]
    [InlineData("#8B5CF6", true)]
    [InlineData("8b5cf6", true)]
    [InlineData(" #22D3EE ", true)]
    [InlineData("#FFF", false)]
    [InlineData("#GG0000", false)]
    [InlineData("rot", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("#+12345", false)]
    public void Colors_are_validated(string? text, bool valid) => Assert.Equal(valid, NovaColor.TryParse(text, out _));

    [Fact]
    public void Colors_round_trip()
    {
        Assert.Equal("#8B5CF6", NovaColor.Parse("#8b5cf6").ToString());
        Assert.Equal("#808B5CF6", NovaColor.Parse("#8B5CF6").WithAlpha(0.5).ToString());
    }

    [Fact]
    public void Contrast_follows_wcag()
    {
        Assert.Equal(21, NovaColor.White.ContrastTo(new NovaColor(0, 0, 0)), 1);
        Assert.Equal(1, NovaColor.White.ContrastTo(NovaColor.White), 3);
    }

    [Theory]
    [InlineData("#8B5CF6")]
    [InlineData("#22D3EE")]
    [InlineData("#F59E0B")]
    [InlineData("#FFFFFF")]
    [InlineData("#000000")]
    [InlineData("#FFFF00")]
    [InlineData("#1E3A8A")]
    public void Text_stays_readable_with_every_accent(string accent)
    {
        foreach (var dark in new[] { true, false })
        {
            var palette = Palette.Create(dark, NovaColor.Parse(accent));
            Assert.True(palette.Text.ContrastTo(palette.Background) >= 7);
            Assert.True(palette.Text.ContrastTo(palette.Surface) >= 7);
            Assert.True(palette.TextMuted.ContrastTo(palette.Surface) >= 4.5);
            Assert.True(palette.AccentText.ContrastTo(palette.Surface) >= 4.5);
            Assert.True(palette.OnAccent.ContrastTo(palette.Accent) >= 3.5);
        }
    }

    [Theory]
    [InlineData("#202020", "#FFFFFF", "#8EE3F0", "#263B50", "#75E9FC", true)]
    [InlineData("#FFFAEF", "#3D3D3D", "#903909", "#FFF5E3", "#1C5E75", false)]
    [InlineData("#2D3236", "#FFFFFF", "#A1BFDE", "#212D3B", "#70EBDE", true)]
    [InlineData("#000000", "#FFFFFF", "#D6B4FD", "#2B2B2B", "#8080FF", true)]
    public void Contrast_themes_use_only_their_own_colors(string window, string text, string highlight, string onHighlight, string link, bool dark)
    {
        var palette = Palette.Contrast(NovaColor.Parse(window), NovaColor.Parse(text), NovaColor.Parse(highlight), NovaColor.Parse(onHighlight), NovaColor.Parse(link));
        Assert.True(palette.IsContrast);
        Assert.Equal(dark, palette.IsDark);
        Assert.All(new[] { palette.Text, palette.TextMuted, palette.Success, palette.Warning, palette.Error, palette.Border }, color =>
        {
            Assert.Equal(text, color.ToString());
            Assert.True(color.ContrastTo(palette.Background) >= 7);
        });
        Assert.Equal([window, window], new[] { palette.Surface, palette.SurfaceAlt }.Select(color => color.ToString()));
        Assert.Equal(palette.Accent, palette.AccentHover);
        Assert.True(palette.AccentText.ContrastTo(palette.Surface) >= 4.5);
        Assert.True(palette.OnAccent.ContrastTo(palette.Accent) >= 4.5);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(40, 100)]
    [InlineData(115, 115)]
    [InlineData(999, AppearanceSettings.MaxTextSize)]
    public void Text_size_is_limited(int saved, int expected)
    {
        var settings = new NovaSettings();
        settings.Appearance.TextSize = saved;
        settings.Normalize();
        Assert.Equal(expected, settings.Appearance.TextSize);
    }

    [Fact]
    public void Dark_palette_matches_the_specification()
    {
        var palette = Palette.Create(true, NovaColor.Parse("#8B5CF6"));
        Assert.Equal(["#090C14", "#111827", "#1A2235", "#8B5CF6", "#22D3EE", "#F8FAFC", "#94A3B8", "#22C55E", "#F59E0B", "#EF4444"],
            new[] { palette.Background, palette.Surface, palette.SurfaceAlt, palette.Accent, palette.Secondary, palette.Text, palette.TextMuted, palette.Success, palette.Warning, palette.Error }
                .Select(color => color.ToString()));
    }

    [Fact]
    public void Glass_never_becomes_invisible()
    {
        var palette = Palette.Create(true, NovaColor.Parse("#8B5CF6"));
        Assert.Equal(255, palette.Glass(0).A);
        Assert.True(palette.Glass(100).A >= 127);
        Assert.Equal(palette.Glass(100), palette.Glass(5000));
    }
}
