namespace Sabtunes.Core.Domain;

/// <summary>
/// Builds the identity used to group tracks into albums.
/// </summary>
public static class AlbumKeys
{
    // Unit separator: never typed into tags, so "A" + "BC" and "AB" + "C" cannot collide.
    private const char Separator = '\u001F';

    /// <summary>
    /// Creates an album key that ignores case and surrounding whitespace.
    /// </summary>
    /// <param name="albumArtist">The album artist (already falling back to the track artist).</param>
    /// <param name="albumTitle">The album title.</param>
    /// <returns>The album key.</returns>
    public static string Create(string albumArtist, string albumTitle)
    {
        ArgumentNullException.ThrowIfNull(albumArtist);
        ArgumentNullException.ThrowIfNull(albumTitle);

        return Normalize(albumArtist) + Separator + Normalize(albumTitle);
    }

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();
}
