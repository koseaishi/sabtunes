using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sabtunes.App.Controls;

/// <summary>
/// A see-through picture made of rectangles on whole pixels. Unlike shapes, it costs nothing to show again on every frame.
/// </summary>
internal sealed class PixelCanvas(int width, int height)
{
    private const double DefaultDpi = 96;

    private readonly int[] _pixels = new int[width * height];

    public int Width => width;

    public int Height => height;

    /// <summary>Gets a pixel as premultiplied ARGB.</summary>
    public int this[int x, int y] => _pixels[(y * width) + x];

    /// <summary>Gets a colour in the form pixels are stored in.</summary>
    /// <param name="color">The colour.</param>
    /// <param name="opacity">How strongly it shows, from 0 to 1.</param>
    /// <returns>The pixel.</returns>
    public static int ToPixel(Color color, double opacity = 1)
    {
        var alpha = color.A / (double)byte.MaxValue * opacity;
        int Part(byte value) => (int)Math.Round(value * alpha);
        return (Part(byte.MaxValue) << 24) | (Part(color.R) << 16) | (Part(color.G) << 8) | Part(color.B);
    }

    /// <summary>Fills a rectangle, replacing what was there. Parts outside the picture are left out.</summary>
    public void Fill(int x, int top, int columnCount, int bottom, int pixel)
    {
        var last = Math.Min(x + columnCount, width);
        for (var y = Math.Max(top, 0); y < Math.Min(bottom, height); y++)
        {
            for (var column = x; column < last; column++)
            {
                _pixels[(y * width) + column] = pixel;
            }
        }
    }

    public BitmapSource ToBitmap()
    {
        var bitmap = BitmapSource.Create(
            width, height, DefaultDpi, DefaultDpi, PixelFormats.Pbgra32, null, _pixels, width * sizeof(int));
        bitmap.Freeze();
        return bitmap;
    }
}
