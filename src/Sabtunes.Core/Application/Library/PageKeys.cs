using System.Globalization;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// The names pages are remembered by.
/// </summary>
public static class PageKeys
{
    /// <summary>The page with every album.</summary>
    public const string Albums = "albums";

    /// <summary>The page with every artist.</summary>
    public const string Artists = "artists";

    /// <summary>The page with the albums saved to listen to later.</summary>
    public const string ListenLater = "later";

    private const string ArtistPrefix = "artist:";
    private const string PlaylistPrefix = "playlist:";

    /// <summary>Gets the page with an artist's albums.</summary>
    /// <param name="artist">The artist.</param>
    /// <returns>Its name.</returns>
    public static string AlbumsOf(string artist)
    {
        ArgumentNullException.ThrowIfNull(artist);
        return ArtistPrefix + artist.ToUpperInvariant();
    }

    /// <summary>Gets a playlist's page.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <returns>Its name.</returns>
    public static string Playlist(long playlistId) => PlaylistPrefix + playlistId.ToString(CultureInfo.InvariantCulture);

    /// <summary>Tells whether a page is a playlist's.</summary>
    /// <param name="page">The page's name.</param>
    /// <returns><see langword="true"/> for a playlist.</returns>
    public static bool IsPlaylist(string page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.StartsWith(PlaylistPrefix, StringComparison.Ordinal);
    }
}
