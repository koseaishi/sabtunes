using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Finds the colour a picture is remembered by: not its average, which is mostly brown or gray, but the average of its
/// strongest range of hues.
/// </summary>
public static class ProminentColor
{
    private const int BytesPerPixel = 4;
    private const int HueRanges = 12;
    private const double DegreesPerRange = 360d / HueRanges;

    // Below this share of the strongest possible colour, a picture counts as black and white.
    private const double LeastColorfulness = 0.04;

    /// <summary>Finds the colour.</summary>
    /// <param name="pixels">The picture, four bytes a pixel: blue, green, red and one that is not used.</param>
    /// <returns>The colour; the average gray for a picture without colours.</returns>
    public static ThemeColor Find(ReadOnlySpan<byte> pixels)
    {
        var count = pixels.Length / BytesPerPixel;
        if (count == 0)
        {
            return new ThemeColor(byte.MaxValue, 0, 0, 0);
        }

        var ranges = new WeightedColor[HueRanges];
        var all = default(WeightedColor);
        for (var i = 0; i < count; i++)
        {
            var pixel = pixels.Slice(i * BytesPerPixel, BytesPerPixel);
            var color = new ThemeColor(byte.MaxValue, pixel[2], pixel[1], pixel[0]);
            var (hue, saturation, value) = color.ToHsv();
            all = all.Add(color, 1);

            // Dark and pale pixels have a hue too, but nobody sees it.
            var range = (int)(hue / DegreesPerRange) % HueRanges;
            ranges[range] = ranges[range].Add(color, saturation * value);
        }

        var strongest = ranges.MaxBy(range => range.Weight);
        return strongest.Weight / count < LeastColorfulness ? all.Average : strongest.Average;
    }

    private readonly record struct WeightedColor(double Red, double Green, double Blue, double Weight)
    {
        public ThemeColor Average => new(byte.MaxValue, Channel(Red), Channel(Green), Channel(Blue));

        public WeightedColor Add(ThemeColor color, double weight) => new(
            Red + (color.R * weight), Green + (color.G * weight), Blue + (color.B * weight), Weight + weight);

        private byte Channel(double sum) => (byte)Math.Round(sum / Weight);
    }
}
