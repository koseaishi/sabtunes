using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.App;

public sealed class SoundPaletteTests
{
    [Theory]
    [InlineData(SoundPictureColors.Heat)]
    [InlineData(SoundPictureColors.Blue)]
    public void StrongerSounds_AreNeverDarker(SoundPictureColors colors)
    {
        var brightness = SoundPalette.Get(colors).Select(BrightnessOf).ToArray();

        // A step of rounding is not visible.
        Assert.All(brightness.Zip(brightness.Skip(1)), pair => Assert.True(pair.Second >= pair.First - 1));
        Assert.True(brightness[^1] > brightness[0] + 200);
    }

    [Theory]
    [InlineData(SoundPictureColors.Heat)]
    [InlineData(SoundPictureColors.Blue)]
    public void Background_IsTheColourOfSilence(SoundPictureColors colors)
    {
        var background = Assert.IsType<System.Windows.Media.SolidColorBrush>(SoundPalette.GetBackground(colors));

        Assert.Equal(SoundPalette.Get(colors)[0], PixelCanvas.ToPixel(background.Color));
    }

    [Fact]
    public void Blue_PassesThroughTheBlueOfSabtunes() =>
        Assert.Contains(SoundPalette.Get(SoundPictureColors.Blue), pixel => (pixel & 0xFFFFFF) == 0x45A7DC);

    private static double BrightnessOf(int pixel) =>
        (0.2126 * ((pixel >> 16) & 0xFF)) + (0.7152 * ((pixel >> 8) & 0xFF)) + (0.0722 * (pixel & 0xFF));
}
