using System.Buffers.Binary;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// How large a picture is, in pixels.
/// </summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public sealed record PictureSize(int Width, int Height)
{
    private const byte MarkerStart = 0xFF;
    private const byte StartOfImage = 0xD8;
    private const byte StartOfScan = 0xDA;
    private const byte FirstFrame = 0xC0;
    private const byte LastFrame = 0xCF;
    private const int MarkerLength = 2;

    // Within a frame segment, counted from its marker: its length (2), the sample precision (1), then these two.
    private const int HeightOffset = 5;
    private const int WidthOffset = 7;
    private const int FrameEnd = 9;

    /// <summary>Reads the size from the start of a JPEG file, without the rest of it.</summary>
    /// <param name="start">The first bytes of the file.</param>
    /// <returns>The size, or <see langword="null"/> when these bytes do not tell.</returns>
    public static PictureSize? ReadJpeg(ReadOnlySpan<byte> start)
    {
        if (start.Length < MarkerLength || start[0] != MarkerStart || start[1] != StartOfImage)
        {
            return null;
        }

        var rest = start[MarkerLength..];
        while (rest.Length >= FrameEnd && rest[0] == MarkerStart && rest[1] != StartOfScan)
        {
            if (IsFrame(rest[1]))
            {
                var height = BinaryPrimitives.ReadUInt16BigEndian(rest[HeightOffset..]);
                var width = BinaryPrimitives.ReadUInt16BigEndian(rest[WidthOffset..]);
                return width > 0 && height > 0 ? new PictureSize(width, height) : null;
            }

            var next = MarkerLength + BinaryPrimitives.ReadUInt16BigEndian(rest[MarkerLength..]);
            if (next > rest.Length)
            {
                return null;
            }

            rest = rest[next..];
        }

        return null;
    }

    // Three markers in the range hold tables instead: DHT, JPG and DAC.
    private static bool IsFrame(byte marker) => marker is >= FirstFrame and <= LastFrame and not (0xC4 or 0xC8 or 0xCC);
}
