using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.Controls;

/// <summary>
/// Draws a song's loudness in the styles of the seek bar.
/// </summary>
internal static class WavePainter
{
    private const double BarWidth = 3;
    private const double BarGap = 2;

    // The reflection is this much lower than the bars, so it does not look like the right side of the music.
    private const double ReflectionShare = 0.47;
    private const double ReflectionOpacity = 0.38;
    private const double RightOpacity = 0.62;

    // In the solid style, the shape leaves room for the peaks around it: more of them the further they stick out.
    private const double PeakOpacity = 0.42;
    private const double SolidShare = 0.8;
    private const double PeakReachPerDecibel = 0.015;
    private const double DecibelsPerLevelDecade = 20;

    // Each layer is lower than the one behind it, so all three can be seen.
    private const double MiddleShare = 0.68;
    private const double TrebleShare = 0.36;

    /// <summary>Draws a wave.</summary>
    /// <param name="waveform">The song.</param>
    /// <param name="style">The style.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="pixelScale">How many pixels a unit of WPF is.</param>
    /// <param name="colors">The colours.</param>
    /// <returns>The picture; empty for the plain line, which has no wave.</returns>
    public static PixelCanvas Paint(
        Waveform waveform, SeekStyle style, int width, int height, double pixelScale, WaveColors colors)
    {
        var canvas = new PixelCanvas(width, height);
        switch (style)
        {
            case SeekStyle.Bars:
                PaintBars(canvas, waveform, pixelScale, colors, height / 2);
                break;
            case SeekStyle.Rising:
                PaintBars(canvas, waveform, pixelScale, colors, height);
                break;
            case SeekStyle.Solid:
                PaintSolid(canvas, waveform, colors);
                break;
            case SeekStyle.LeftRight:
                PaintLeftRight(canvas, waveform, pixelScale, colors);
                break;
            case SeekStyle.Layers:
                PaintLayer(canvas, waveform.Fold(SoundChannel.Bass, width), 1, PixelCanvas.ToPixel(colors.Bass, colors.LayerOpacity));
                PaintLayer(canvas, waveform.Fold(SoundChannel.Middle, width), MiddleShare, PixelCanvas.ToPixel(colors.Middle, colors.LayerOpacity));
                PaintLayer(canvas, waveform.Fold(SoundChannel.Treble, width), TrebleShare, PixelCanvas.ToPixel(colors.Treble, colors.LayerOpacity));
                break;
            case SeekStyle.Line:
            default:
                break;
        }

        return canvas;
    }

    // Standing on the base line; what is below it holds the reflection.
    private static void PaintBars(PixelCanvas canvas, Waveform waveform, double pixelScale, WaveColors colors, int baseLine)
    {
        var bars = BarLayout.For(canvas.Width, pixelScale);
        var levels = waveform.Fold(SoundChannel.Loudness, bars.Count);
        var scale = LoudnessScale.FitTo(levels);
        var fill = PixelCanvas.ToPixel(colors.Fill);
        var reflection = PixelCanvas.ToPixel(colors.Fill, ReflectionOpacity);
        var hasReflection = baseLine < canvas.Height;
        for (var i = 0; i < bars.Count; i++)
        {
            var height = scale.GetHeight(levels[i]);
            canvas.Fill(bars.LeftOf(i), baseLine - Rounded(height * baseLine, bars.Line), bars.Width, baseLine, fill);
            if (hasReflection)
            {
                var top = baseLine + bars.Line;
                canvas.Fill(bars.LeftOf(i), top, bars.Width, top + Rounded(height * baseLine * ReflectionShare, bars.Line), reflection);
            }
        }
    }

    private static void PaintSolid(PixelCanvas canvas, Waveform waveform, WaveColors colors)
    {
        var levels = waveform.Fold(SoundChannel.Loudness, canvas.Width);
        var peaks = waveform.Fold(SoundChannel.Peak, canvas.Width);
        var scale = LoudnessScale.FitTo(levels);
        var fill = PixelCanvas.ToPixel(colors.Fill);
        var pale = PixelCanvas.ToPixel(colors.Fill, PeakOpacity);
        for (var x = 0; x < canvas.Width; x++)
        {
            var height = scale.GetHeight(levels[x]);
            var peak = height == 0 ? 0 : DecibelsPerLevelDecade * Math.Log10(peaks[x] / levels[x]);
            var solid = height * SolidShare;
            PaintCentred(canvas, x, Math.Min(1, solid + (height * PeakReachPerDecibel * Math.Max(0, peak))), pale);
            PaintCentred(canvas, x, solid, fill);
        }
    }

    private static void PaintLeftRight(PixelCanvas canvas, Waveform waveform, double pixelScale, WaveColors colors)
    {
        var bars = BarLayout.For(canvas.Width, pixelScale);
        var left = waveform.Fold(SoundChannel.Left, bars.Count);
        var right = waveform.Fold(SoundChannel.Right, bars.Count);

        // One scale for both, so a side that is quieter looks quieter.
        var scale = LoudnessScale.FitTo([.. left, .. right]);
        var middle = canvas.Height / 2;
        var room = middle - bars.Line;
        var fill = PixelCanvas.ToPixel(colors.Fill);
        var pale = PixelCanvas.ToPixel(colors.Fill, RightOpacity);
        for (var i = 0; i < bars.Count; i++)
        {
            canvas.Fill(bars.LeftOf(i), middle - Rounded(scale.GetHeight(left[i]) * room, bars.Line), bars.Width, middle, fill);
            var top = middle + bars.Line;
            canvas.Fill(bars.LeftOf(i), top, bars.Width, top + Rounded(scale.GetHeight(right[i]) * room, bars.Line), pale);
        }
    }

    private static void PaintLayer(PixelCanvas canvas, float[] levels, double share, int pixel)
    {
        var scale = LoudnessScale.FitTo(levels);
        for (var x = 0; x < levels.Length; x++)
        {
            PaintCentred(canvas, x, scale.GetHeight(levels[x]) * share, pixel);
        }
    }

    // Always at least a thin line, so silence can still be seen and clicked.
    private static void PaintCentred(PixelCanvas canvas, int x, double share, int pixel)
    {
        var half = (int)Math.Round(share * canvas.Height / 2);
        var middle = canvas.Height / 2;
        canvas.Fill(x, middle - half, 1, middle + Math.Max(half, 1), pixel);
    }

    private static int Rounded(double height, int smallest) => Math.Max(smallest, (int)Math.Round(height));

    // Bars on whole pixels. Line is the thinnest one worth drawing.
    private readonly record struct BarLayout(int Count, int Width, int Step, int Line)
    {
        public static BarLayout For(int width, double pixelScale)
        {
            var bar = Rounded(BarWidth * pixelScale, 1);
            var gap = Rounded(BarGap * pixelScale, 1);
            return new BarLayout(Math.Max(1, (width + gap) / (bar + gap)), bar, bar + gap, Rounded(pixelScale, 1));
        }

        public int LeftOf(int bar) => bar * Step;
    }
}
