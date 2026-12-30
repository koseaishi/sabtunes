using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Writes a small cover: as JPEG, or as PNG when parts of it are see-through. JPEG cannot keep those, and would show whatever
/// colour is hidden in them.
/// </summary>
/// <remarks>Both under the name they are asked for: what reads them goes by the content.</remarks>
internal static class CoverFile
{
    /// <summary>Writes the picture so that nobody ever reads half of it.</summary>
    /// <param name="path">Where to. The folder is made when it is missing.</param>
    /// <param name="picture">The picture.</param>
    /// <param name="jpegQuality">How good it is as JPEG, from 1 to 100.</param>
    public static void Write(string path, BitmapSource picture, int jpegQuality)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";
        using (var file = File.Create(temporaryPath))
        {
            BitmapEncoder encoder = IsSeeThrough(picture) ? new PngBitmapEncoder() : new JpegBitmapEncoder { QualityLevel = jpegQuality };
            encoder.Frames.Add(BitmapFrame.Create(picture));
            encoder.Save(file);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    private static bool IsSeeThrough(BitmapSource picture)
    {
        var bitmap = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
        var bytesPerPixel = bitmap.Format.BitsPerPixel / 8;
        var stride = bitmap.PixelWidth * bytesPerPixel;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);

        // The last byte of each pixel tells how solid it is.
        for (var i = bytesPerPixel - 1; i < pixels.Length; i += bytesPerPixel)
        {
            if (pixels[i] < byte.MaxValue)
            {
                return true;
            }
        }

        return false;
    }
}
