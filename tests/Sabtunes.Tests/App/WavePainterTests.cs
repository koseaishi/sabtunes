using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Tests.Fakes;
using static Sabtunes.Tests.Fakes.FakeAudioDecoder;

namespace Sabtunes.Tests.App;

public sealed class WavePainterTests
{
    private const int Width = 200;
    private const int Height = 40;

    private static readonly WaveColors AllColors = new(Colors.Blue, Colors.Red, Colors.Yellow, Colors.White, 1);

    [Theory]
    [InlineData(SeekStyle.Bars)]
    [InlineData(SeekStyle.Solid)]
    [InlineData(SeekStyle.Rising)]
    [InlineData(SeekStyle.LeftRight)]
    [InlineData(SeekStyle.Layers)]
    public async Task EveryStyle_IsLowWhereTheSongIsQuiet_AndHighWhereItIsLoud(SeekStyle style)
    {
        var canvas = WavePainter.Paint(await MeasureQuietThenLoudAsync(), style, Width, Height, 1, AllColors);

        Assert.True(InkIn(canvas, 0, Width / 2) * 2 < InkIn(canvas, Width / 2, Width));
    }

    [Fact]
    public async Task Rising_StandsOnTheBottomEdge()
    {
        var canvas = WavePainter.Paint(await MeasureQuietThenLoudAsync(), SeekStyle.Rising, Width, Height, 1, AllColors);

        Assert.Equal(PixelCanvas.ToPixel(Colors.Blue), canvas[0, Height - 1]);
        Assert.Equal(0, canvas[0, 0]);
    }

    [Fact]
    public async Task Bars_MirrorAtTheMiddle()
    {
        var canvas = WavePainter.Paint(await MeasureQuietThenLoudAsync(), SeekStyle.Bars, Width, Height, 1, AllColors);

        Assert.Equal(PixelCanvas.ToPixel(Colors.Blue), canvas[0, (Height / 2) - 1]);
        Assert.Equal(0, canvas[0, Height / 2]);
        Assert.NotEqual(0, canvas[0, (Height / 2) + 1]);
    }

    [Theory]
    [InlineData(SeekStyle.Bars)]
    [InlineData(SeekStyle.Solid)]
    [InlineData(SeekStyle.Rising)]
    [InlineData(SeekStyle.LeftRight)]
    [InlineData(SeekStyle.Layers)]
    public void Silence_IsStillAThinLine(SeekStyle style)
    {
        var canvas = WavePainter.Paint(Waveform.Silence, style, Width, Height, 1, AllColors);

        Assert.InRange(InkIn(canvas, 0, Width), 1, Width * 3);
    }

    private static int InkIn(PixelCanvas canvas, int from, int to) =>
        Enumerable.Range(from, to - from).Sum(x => Enumerable.Range(0, Height).Count(y => canvas[x, y] != 0));

    private static async Task<Waveform> MeasureQuietThenLoudAsync()
    {
        var decoder = new FakeAudioDecoder();
        decoder.Songs["song"] = new FakeSong(2, time =>
        {
            // Something in each of the three layers.
            var sample = Math.Sin(2 * Math.PI * 80 * time) + Math.Sin(2 * Math.PI * 800 * time) + Math.Sin(2 * Math.PI * 8000 * time);
            sample *= time < 1 ? 0.01 : 0.3;
            return (sample, sample);
        });
        var analysis = new SoundAnalysisService(decoder, new FakeSoundGraphStore(), NullLogger<SoundAnalysisService>.Instance);
        return (await analysis.GetGraphAsync("song", CancellationToken.None))!.Graph.Waveform;
    }
}
