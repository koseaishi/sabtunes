using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// The genre of every song. One without a tag gets the most common genre of its album, or else of its artist.
/// </summary>
internal sealed class LibraryGenres
{
    private readonly Dictionary<string, string> _byAlbum;
    private readonly Dictionary<string, string> _byArtist;
    private readonly Dictionary<string, IReadOnlySet<GenreFamily>> _families = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="LibraryGenres"/> class.</summary>
    /// <param name="tracks">Every song in the library.</param>
    public LibraryGenres(IReadOnlyList<Track> tracks)
    {
        var tagged = tracks.Where(track => track.Genre.Length > 0).ToList();
        _byAlbum = MostCommon(tagged, track => track.AlbumKey, StringComparer.Ordinal);
        _byArtist = MostCommon(tagged, track => track.Artist, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets a song's genre.</summary>
    /// <param name="track">The song.</param>
    /// <returns>The genre, or empty when nothing is known.</returns>
    public string Of(Track track) => track.Genre.Length > 0
        ? track.Genre
        : _byAlbum.GetValueOrDefault(track.AlbumKey) ?? _byArtist.GetValueOrDefault(track.Artist) ?? "";

    /// <summary>Gets the kinds of music a song belongs to.</summary>
    /// <param name="track">The song.</param>
    /// <returns>The families.</returns>
    public IReadOnlySet<GenreFamily> FamiliesOf(Track track)
    {
        var genre = Of(track);
        if (!_families.TryGetValue(genre, out var families))
        {
            families = GenreText.FindFamilies(genre);
            _families.Add(genre, families);
        }

        return families;
    }

    private static Dictionary<string, string> MostCommon(
        IEnumerable<Track> tagged, Func<Track, string> key, StringComparer comparer) => tagged
        .GroupBy(key, comparer)
        // A group is never empty, so it has a most common genre.
        .ToDictionary(group => group.Key, group => group.GroupBy(track => track.Genre).MaxBy(genre => genre.Count())!.Key, comparer);
}
