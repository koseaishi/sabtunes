using System.Runtime.InteropServices;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Knows which exceptions WPF imaging (WIC) throws for corrupt or unsupported images.
/// </summary>
public static class ImageDecoding
{
    /// <summary>
    /// Tells whether an exception means the image bytes could not be decoded.
    /// </summary>
    /// <param name="exception">The exception thrown while decoding.</param>
    /// <returns><see langword="true"/> for decode failures.</returns>
    public static bool IsDecodeFailure(Exception exception) =>
        exception is NotSupportedException
            or FileFormatException
            or ArgumentException
            or COMException
            or OverflowException
            or InvalidOperationException;
}
