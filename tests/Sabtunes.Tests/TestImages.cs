using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sabtunes.Tests;

internal static class TestImages
{
    private const int BytesPerPixel = 4;
    private const double Dpi = 96;

    /// <summary>Creates a PNG of one color.</summary>
    public static byte[] CreatePng(Color color, int width = 300, int height = 300)
    {
        var pixels = new byte[width * height * BytesPerPixel];
        for (var i = 0; i < pixels.Length; i += BytesPerPixel)
        {
            (pixels[i], pixels[i + 1], pixels[i + 2]) = (color.B, color.G, color.R);
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(
            BitmapSource.Create(width, height, Dpi, Dpi, PixelFormats.Bgr32, null, pixels, width * BytesPerPixel)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
