using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.Core.Appearance;

public sealed class ThemeColorTests
{
    [Theory]
    [InlineData("#E07B3C", 255, 0xE0, 0x7B, 0x3C)]
    [InlineData("e07b3c", 255, 0xE0, 0x7B, 0x3C)]
    [InlineData("#80E07B3C", 0x80, 0xE0, 0x7B, 0x3C)]
    [InlineData("#F80", 255, 0xFF, 0x88, 0x00)]
    [InlineData("rgb(224, 123, 60)", 255, 224, 123, 60)]
    [InlineData("rgba(224,123,60,0.5)", 128, 224, 123, 60)]
    [InlineData("  #000000  ", 255, 0, 0, 0)]
    public void TryParse_ReadsEveryFormat(string text, int a, int r, int g, int b)
    {
        Assert.True(ThemeColor.TryParse(text, out var color));
        Assert.Equal(new ThemeColor((byte)a, (byte)r, (byte)g, (byte)b), color);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("rgb(300, 0, 0)")]
    [InlineData("rgba(1, 2, 3, 2)")]
    [InlineData("rgb(1, 2)")]
    public void TryParse_RejectsNonColours(string? text) => Assert.False(ThemeColor.TryParse(text, out _));

    [Fact]
    public void ToString_DropsAlphaOnlyWhenSolid()
    {
        Assert.Equal("#E07B3C", new ThemeColor(255, 0xE0, 0x7B, 0x3C).ToString());
        Assert.Equal("#00000000", new ThemeColor(0, 0, 0, 0).ToString());
    }

    [Theory]
    [InlineData("#E07B3C")]
    [InlineData("#1F5E8D")]
    [InlineData("#FFFFFF")]
    [InlineData("#000000")]
    [InlineData("#7F7F7F")]
    public void Hsv_RoundTrips(string hex)
    {
        Assert.True(ThemeColor.TryParse(hex, out var color));

        var (hue, saturation, value) = color.ToHsv();

        Assert.Equal(color, ThemeColor.FromHsv(hue, saturation, value));
    }
}
