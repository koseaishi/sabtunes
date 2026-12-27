using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// Turns downloaded bytes into pictures.
/// </summary>
internal static class Pictures
{
    /// <summary>Decodes a picture; call it from any thread.</summary>
    /// <param name="bytes">The picture file's bytes.</param>
    /// <param name="width">How wide to unpack it, in pixels, whatever size it claims to be.</param>
    /// <returns>The picture, or <see langword="null"/> when the bytes are not one.</returns>
    public static ImageSource? Decode(byte[] bytes, int width)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = width;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or FileFormatException or ArgumentException
            or COMException or OverflowException or InvalidOperationException)
        {
            // What Windows' image code throws for damaged files and for web pages that are no picture at all.
            return null;
        }
    }
}
