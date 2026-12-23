using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// What each album can be found by: its title, album artist, and the titles and artists of its tracks,
/// folded once (see <see cref="AlbumQuery.Fold"/>) so searching while typing stays cheap.
/// </summary>
public sealed class AlbumSearchIndex
{
    // Fields are joined by a line break; search words never contain one, so a word cannot match across two fields.
    private const char FieldSeparator = '\n';

    private readonly Dictionary<long, string> _text;

    private AlbumSearchIndex(Dictionary<long, string> text)
    {
        _text = text;
    }

    /// <summary>Gets an index that knows no tracks: albums are found by title and album artist only.</summary>
    public static AlbumSearchIndex Empty { get; } = new([]);

    /// <summary>Builds the index.</summary>
    /// <param name="albums">The albums.</param>
    /// <param name="trackText">Per album id, its track titles and artists (see <see cref="ILibraryRepository.GetAlbumTrackText"/>).</param>
    /// <returns>The index.</returns>
    public static AlbumSearchIndex Build(IEnumerable<AlbumSummary> albums, IReadOnlyDictionary<long, string> trackText)
    {
        ArgumentNullException.ThrowIfNull(albums);
        ArgumentNullException.ThrowIfNull(trackText);

        var text = new Dictionary<long, string>();
        foreach (var album in albums)
        {
            var tracks = trackText.GetValueOrDefault(album.Id, "");
            text[album.Id] = AlbumQuery.Fold(string.Join(FieldSeparator, album.Title, album.AlbumArtist, tracks));
        }

        return new AlbumSearchIndex(text);
    }

    /// <summary>Gets whether every search word is somewhere in the album.</summary>
    /// <param name="album">The album.</param>
    /// <param name="foldedTerms">The search words, already folded.</param>
    /// <returns><see langword="true"/> when every word matches the album, its artist or one of its tracks.</returns>
    public bool Matches(AlbumSummary album, IReadOnlyList<string> foldedTerms)
    {
        ArgumentNullException.ThrowIfNull(album);
        ArgumentNullException.ThrowIfNull(foldedTerms);

        // An album added after the index was built is still found by its own title and artist.
        var text = _text.TryGetValue(album.Id, out var indexed)
            ? indexed
            : AlbumQuery.Fold(string.Join(FieldSeparator, album.Title, album.AlbumArtist));
        return foldedTerms.All(term => text.Contains(term, StringComparison.Ordinal));
    }
}
