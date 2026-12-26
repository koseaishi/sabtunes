using System.Windows;
using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Tests.App;

public sealed class SoundPicturePainterTests
{
    private const int RowCount = 2;
    private const int Width = 10;

    // 1000 seconds with 10 columns each. Only the bottom row has sound, from 502.3 s on, which is in the middle of one of
    // the 2000 columns of the overview.
    private static readonly AudioSpectrum Spectrum = CreateSpectrum();

    [Fact]
    public void WholeSong_IsDrawnFromStartToEnd()
    {
        var pixels = PaintBottomRow(start: 0, seconds: 1000);

        Assert.All(pixels[..5], IsDark);
        Assert.All(pixels[6..], IsBright);
    }

    [Fact]
    public void FewerOverviewColumnsThanPixels_IsDrawnFromTheDetail()
    {
        // 0.2 s for each pixel, and 0.5 s for each column of the overview: from there, some would be in between.
        var pixels = PaintBottomRow(start: 501.3, seconds: 2);

        Assert.All(pixels[..5], IsDark);
        Assert.All(pixels[6..], IsBright);
    }

    [Fact]
    public void EndOfTheSong_IsDrawnToTheLastPixel() => Assert.All(PaintBottomRow(start: 998, seconds: 2), IsBright);

    [Fact]
    public void NoLength_DoesNotFail() => Assert.Equal(Width, PaintBottomRow(0, 0).Length);

    private static void IsBright(int pixel) => Assert.Equal(SoundPalette.Get(SoundPictureColors.Heat)[^1], pixel);

    private static void IsDark(int pixel) => Assert.Equal(SoundPalette.Get(SoundPictureColors.Heat)[0], pixel);

    private static int[] PaintBottomRow(double start, double seconds)
    {
        var painter = new SoundPicturePainter(Spectrum, SoundPictureKind.Musical, SoundPictureColors.Heat, Width);
        painter.Paint(start, seconds);
        var pixels = new int[Width];
        painter.Bitmap.CopyPixels(new Int32Rect(0, RowCount - 1, Width, 1), pixels, Width * sizeof(int), 0);
        return pixels;
    }

    private static AudioSpectrum CreateSpectrum()
    {
        var detail = Enumerable.Range(0, 10000).SelectMany(column => new byte[] { column < 5023 ? (byte)0 : (byte)250, 0 });
        var picture = new SpectrumPicture(RowCount, detail.ToArray(), shareBelowTop: 1);
        return new AudioSpectrum(44100, 10, picture, picture);
    }
}
