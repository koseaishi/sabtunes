using System.Globalization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Turns photos the right way up. Phones store them as the sensor saw them, with a note (EXIF) of how the phone was held.
/// </summary>
internal static class PictureOrientation
{
    private const string OrientationQuery = "System.Photo.Orientation";

    // From this value on width and height change places.
    private const int FirstOnItsSide = 5;

    // By the value of the note, which starts at 1: how a stored pixel gets to where it belongs.
    private static readonly Matrix[] Turns =
    [
        Matrix.Identity,
        new(-1, 0, 0, 1, 0, 0),
        new(-1, 0, 0, -1, 0, 0),
        new(1, 0, 0, -1, 0, 0),
        new(0, 1, 1, 0, 0, 0),
        new(0, 1, -1, 0, 0, 0),
        new(0, -1, -1, 0, 0, 0),
        new(0, -1, 1, 0, 0, 0),
    ];

    /// <summary>Reads the note.</summary>
    /// <param name="picture">The picture, with its stream still open.</param>
    /// <returns>A value from 1 (upright) to 8; 1 when there is no note.</returns>
    public static int Read(BitmapFrame picture)
    {
        try
        {
            var value = (picture.Metadata as BitmapMetadata)?.GetQuery(OrientationQuery);
            var orientation = Convert.ToInt32(value ?? 1, CultureInfo.InvariantCulture);
            return orientation >= 1 && orientation <= Turns.Length ? orientation : 1;
        }
        catch (Exception ex) when (ImageDecoding.IsDecodeFailure(ex) || ex is IOException or InvalidCastException)
        {
            // The format keeps no such note, or it is damaged. The picture itself is fine.
            return 1;
        }
    }

    /// <summary>Tells whether the stored picture lies on its side.</summary>
    /// <param name="orientation">What <see cref="Read"/> gave.</param>
    /// <returns>Whether its width is the height it is shown with.</returns>
    public static bool IsOnItsSide(int orientation) => orientation >= FirstOnItsSide;

    /// <summary>Turns a picture upright.</summary>
    /// <param name="picture">The stored picture.</param>
    /// <param name="orientation">What <see cref="Read"/> gave.</param>
    /// <returns>The picture as it is to be shown.</returns>
    public static BitmapSource Turn(BitmapSource picture, int orientation) =>
        orientation == 1 ? picture : new TransformedBitmap(picture, new MatrixTransform(Turns[orientation - 1]));
}
