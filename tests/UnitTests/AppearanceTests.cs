using NovaOS.Core.Appearance;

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
