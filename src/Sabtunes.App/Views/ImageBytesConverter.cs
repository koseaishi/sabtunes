using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.App.Views;

/// <summary>
/// Shows an encoded picture; one that cannot be decoded shows as nothing.
/// </summary>
public sealed class ImageBytesConverter : IValueConverter
{
    // Sharp on a 2x display at the size the tag editor shows it.
    private const int DecodePixelWidth = 400;

    public object? Convert(object? value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not byte[] bytes)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = DecodePixelWidth;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ImageDecoding.IsDecodeFailure(ex))
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
