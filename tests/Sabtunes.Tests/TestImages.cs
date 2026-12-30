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
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (color.B, color.G, color.R, color.A);
        }

        return Encode(new PngBitmapEncoder(), pixels, width, height, metadata: null);
    }

    /// <summary>Creates a JPEG whose four quarters have different colors, with a note of how the camera was held.</summary>
    /// <param name="quarters">The colors: top left, top right, bottom left and bottom right.</param>
    /// <param name="orientation">The EXIF orientation, from 1 to 8.</param>
    public static byte[] CreatePhoto(IReadOnlyList<Color> quarters, ushort orientation)
    {
        const int Side = 400;
        var pixels = new byte[Side * Side * BytesPerPixel];
        for (var i = 0; i < Side * Side; i++)
        {
            var color = quarters[(i / Side / (Side / 2) * 2) + (i % Side / (Side / 2))];
            var at = i * BytesPerPixel;
            (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (color.B, color.G, color.R, color.A);
        }

        var metadata = new BitmapMetadata("jpg");
        metadata.SetQuery("/app1/ifd/{ushort=274}", orientation);
        return Encode(new JpegBitmapEncoder { QualityLevel = 100 }, pixels, Side, Side, metadata);
    }

    private static byte[] Encode(BitmapEncoder encoder, byte[] pixels, int width, int height, BitmapMetadata? metadata)
    {
        var picture = BitmapSource.Create(width, height, Dpi, Dpi, PixelFormats.Bgra32, null, pixels, width * BytesPerPixel);
        encoder.Frames.Add(BitmapFrame.Create(picture, null, metadata, null));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
