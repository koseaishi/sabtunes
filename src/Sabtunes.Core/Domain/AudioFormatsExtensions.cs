namespace Sabtunes.Core.Domain;

/// <summary>
/// Questions about <see cref="AudioFormats"/>.
/// </summary>
public static class AudioFormatsExtensions
{
    /// <summary>Tells whether a song, or at least one song of an album, has a format that is looked for.</summary>
    /// <param name="formats">The formats it has.</param>
    /// <param name="wanted">The formats looked for; <see cref="AudioFormats.None"/> for any.</param>
    /// <returns><see langword="true"/> when it has one of them, or any will do.</returns>
    public static bool IsAnyOf(this AudioFormats formats, AudioFormats wanted) =>
        wanted == AudioFormats.None || (formats & wanted) != AudioFormats.None;
}
