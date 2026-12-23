using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Which songs of an album the search found, so the album panel can point them out.
/// </summary>
public sealed class TrackSearchMatch
{
    private readonly string[] _terms;

    /// <summary>Initializes a new instance of the <see cref="TrackSearchMatch"/> class.</summary>
    /// <param name="search">The search text; blank matches no song.</param>
    public TrackSearchMatch(string? search)
    {
        _terms = AlbumQuery.SplitTerms(search).Select(AlbumQuery.Fold).ToArray();
    }

    /// <summary>Gets whether there is a search at all.</summary>
    public bool IsActive => _terms.Length > 0;

    /// <summary>
    /// Gets whether the search found this song: it holds every search word the album's own title and artist
    /// do not. When the album matched by itself, a song counts if any search word is in it.
    /// </summary>
    /// <param name="track">The song.</param>
    /// <param name="albumTitle">The album's title.</param>
    /// <param name="albumArtist">The album's artist.</param>
    /// <returns><see langword="true"/> when the song should be pointed out.</returns>
    public bool IsMatch(Track track, string albumTitle, string albumArtist)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (!IsActive)
        {
            return false;
        }

        var album = AlbumQuery.Fold($"{albumTitle}\n{albumArtist}");
        var song = AlbumQuery.Fold($"{track.Title}\n{track.Artist}");
        var leftOver = _terms.Where(term => !album.Contains(term, StringComparison.Ordinal)).ToList();
        return leftOver.Count > 0
            ? leftOver.All(term => song.Contains(term, StringComparison.Ordinal))
            : _terms.Any(term => song.Contains(term, StringComparison.Ordinal));
    }
}
