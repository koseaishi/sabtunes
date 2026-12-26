namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// Rules for pictures stored in music files.
/// </summary>
public static class FileCover
{
    /// <summary>The largest picture accepted. FLAC files cannot hold more than 16 MB.</summary>
    public const int MaximumBytes = 15 * 1024 * 1024;

    private static ReadOnlySpan<byte> JpegStart => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> PngStart => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Gets the picture's type. Only the two that every player shows are accepted, told from the content since file
    /// names can be wrong.
    /// </summary>
    /// <param name="image">The picture.</param>
    /// <returns>The MIME type, or <see langword="null"/> when it is neither JPEG nor PNG.</returns>
    public static string? FindMimeType(ReadOnlySpan<byte> image) =>
        image.StartsWith(JpegStart) ? "image/jpeg" : image.StartsWith(PngStart) ? "image/png" : null;

    /// <summary>Tells whether two files have the same cover.</summary>
    /// <param name="first">A cover, or <see langword="null"/> for none.</param>
    /// <param name="second">The other cover, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when they are the same, or both missing.</returns>
    public static bool AreSame(byte[]? first, byte[]? second) =>
        first is null || second is null ? first == second : first.AsSpan().SequenceEqual(second);
}
