using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sabtunes.App.Controls;

/// <summary>
/// Finds the colours a cover is known by.
/// </summary>
internal static class CoverColors
{
    // Small enough to look at every pixel at once. Finer detail does not change what a cover looks like.
    private const int SampleSize = 32;
    private const int BytesPerPixel = 4;
    private const int HueCount = 12;
    private const double FullCircle = 360;

    // Below this a pixel is grey to the eye, whatever its hue.
    private const double LeastColour = 0.12;

    // A cover with less colour than this counts as black and white.
    private const double LeastColourfulShare = 0.02;

    /// <summary>Finds the strongest colours, the most important first.</summary>
    /// <param name="cover">The cover.</param>
    /// <param name="count">How many to find.</param>
    /// <returns>The colours; from the first on again when there are fewer.</returns>
    public static IReadOnlyList<Color> Find(BitmapSource cover, int count)
    {
        var pixels = Sample(cover);
        var hues = new (double Weight, double R, double G, double B)[HueCount];
        var all = (Weight: 0d, R: 0d, G: 0d, B: 0d);
        for (var i = 0; i < pixels.Length; i += BytesPerPixel)
        {
            var (b, g, r) = (pixels[i], pixels[i + 1], pixels[i + 2]);
            var solidity = pixels[i + 3] / (double)byte.MaxValue;
            all = Add(all, solidity, r, g, b);
            var strongest = Math.Max(r, Math.Max(g, b));
            var colour = (strongest - Math.Min(r, Math.Min(g, b))) / (double)byte.MaxValue;
            if (colour >= LeastColour)
            {
                var hue = (int)(HueOf(r, g, b) / FullCircle * HueCount) % HueCount;
                hues[hue] = Add(hues[hue], colour * solidity, r, g, b);
            }
        }

        var found = hues.Where(hue => hue.Weight / all.Weight >= LeastColourfulShare)
            .OrderByDescending(hue => hue.Weight)
            .Take(count)
            .DefaultIfEmpty(all)
            .Select(Average)
            .ToList();
        return Enumerable.Range(0, count).Select(i => found[i % found.Count]).ToList();
    }

    private static byte[] Sample(BitmapSource cover)
    {
        var scale = new ScaleTransform((double)SampleSize / cover.PixelWidth, (double)SampleSize / cover.PixelHeight);

        // Made smaller with its colours toned down by how see-through they are, or hidden ones would mix with their neighbours.
        var toned = new FormatConvertedBitmap(cover, PixelFormats.Pbgra32, null, 0);
        var small = new FormatConvertedBitmap(new TransformedBitmap(toned, scale), PixelFormats.Bgra32, null, 0);
        var pixels = new byte[small.PixelWidth * small.PixelHeight * BytesPerPixel];
        small.CopyPixels(new Int32Rect(0, 0, small.PixelWidth, small.PixelHeight), pixels, small.PixelWidth * BytesPerPixel, 0);
        return pixels;
    }

    private static (double Weight, double R, double G, double B) Add(
        (double Weight, double R, double G, double B) sum, double weight, byte r, byte g, byte b) =>
        (sum.Weight + weight, sum.R + (r * weight), sum.G + (g * weight), sum.B + (b * weight));

    // Black for a cover of which nothing can be seen.
    private static Color Average((double Weight, double R, double G, double B) sum) => sum.Weight == 0
        ? Colors.Black
        : Color.FromRgb((byte)Math.Round(sum.R / sum.Weight), (byte)Math.Round(sum.G / sum.Weight), (byte)Math.Round(sum.B / sum.Weight));

    // The angle on the colour wheel: red at 0, green at 120, blue at 240.
    private static double HueOf(double r, double g, double b)
    {
        const double Sixth = FullCircle / 6;

        var strongest = Math.Max(r, Math.Max(g, b));
        var range = strongest - Math.Min(r, Math.Min(g, b));
        var place = strongest == r ? (g - b) / range : strongest == g ? 2 + ((b - r) / range) : 4 + ((r - g) / range);
        return ((place * Sixth) + FullCircle) % FullCircle;
    }
}
