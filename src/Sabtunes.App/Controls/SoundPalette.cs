using System.Windows.Media;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Controls;

/// <summary>
/// The colours of the audio picture. Each gets steadily brighter, so stronger sounds always stand out.
/// </summary>
internal static class SoundPalette
{
    /// <summary>The number of colours, from the weakest sound to the strongest.</summary>
    public const int Size = 256;

    private static readonly int[] Heat = Blend(
        Color.FromRgb(10, 9, 16),
        Color.FromRgb(52, 18, 86),
        Color.FromRgb(133, 32, 98),
        Color.FromRgb(208, 65, 62),
        Color.FromRgb(247, 147, 40),
        Color.FromRgb(252, 240, 170));

    // Heat turned cold: violet where heat is dark and red, the blue of Sabtunes (#45A7DC) where it glows.
    private static readonly int[] Blue = Blend(
        Color.FromRgb(10, 9, 16),
        Color.FromRgb(46, 18, 92),
        Color.FromRgb(98, 44, 158),
        Color.FromRgb(92, 98, 206),
        Color.FromRgb(69, 167, 220),
        Color.FromRgb(196, 238, 252));

    private static readonly Brush HeatBackground = CreateBackground(Heat);
    private static readonly Brush BlueBackground = CreateBackground(Blue);

    /// <summary>Gets the colour of silence.</summary>
    /// <param name="colors">Which colours.</param>
    /// <returns>A brush of the darkest one.</returns>
    public static Brush GetBackground(SoundPictureColors colors) =>
        colors == SoundPictureColors.Blue ? BlueBackground : HeatBackground;

    /// <summary>Gets the colours as pixels.</summary>
    /// <param name="colors">Which colours.</param>
    /// <returns><see cref="Size"/> pixels, weakest first.</returns>
    public static IReadOnlyList<int> Get(SoundPictureColors colors) => colors == SoundPictureColors.Blue ? Blue : Heat;

    /// <summary>Spreads the colours over a range of stored strengths.</summary>
    /// <param name="colors">Which colours.</param>
    /// <param name="top">The strength that gets the brightest colour.</param>
    /// <param name="range">How many steps below it the darkest colour is reached.</param>
    /// <returns>The pixel for every strength.</returns>
    public static int[] Spread(SoundPictureColors colors, byte top, double range)
    {
        var palette = Get(colors);
        var pixels = new int[byte.MaxValue + 1];
        for (var strength = 0; strength < pixels.Length; strength++)
        {
            var share = Math.Clamp((strength - top + range) / range, 0, 1);
            pixels[strength] = palette[(int)Math.Round(share * (Size - 1))];
        }

        return pixels;
    }

    private static SolidColorBrush CreateBackground(int[] palette)
    {
        var bytes = BitConverter.GetBytes(palette[0]);
        var brush = new SolidColorBrush(Color.FromRgb(bytes[2], bytes[1], bytes[0]));
        brush.Freeze();
        return brush;
    }

    private static int[] Blend(params Color[] stops)
    {
        var pixels = new int[Size];
        for (var i = 0; i < Size; i++)
        {
            var place = i / (double)(Size - 1) * (stops.Length - 1);
            var stop = Math.Min((int)place, stops.Length - 2);
            var share = place - stop;
            byte Mix(byte from, byte to) => (byte)Math.Round(from + ((to - from) * share));
            pixels[i] = PixelCanvas.ToPixel(Color.FromRgb(
                Mix(stops[stop].R, stops[stop + 1].R),
                Mix(stops[stop].G, stops[stop + 1].G),
                Mix(stops[stop].B, stops[stop + 1].B)));
        }

        return pixels;
    }
}
