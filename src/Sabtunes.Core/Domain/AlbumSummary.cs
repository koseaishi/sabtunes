namespace Sabtunes.Core.Domain;

/// <summary>
/// The album data the album grid needs, read from the precomputed albums table.
/// </summary>
/// <param name="Id">The album's database id.</param>
/// <param name="Key">The album key (see <see cref="AlbumKeys"/>).</param>
/// <param name="AlbumArtist">The album artist as tagged.</param>
/// <param name="Title">The album title as tagged.</param>
/// <param name="Year">The release year, or 0 when unknown.</param>
/// <param name="TrackCount">The number of tracks in the library for this album.</param>
/// <param name="DateAddedTicks">When the album first appeared in the library, in UTC ticks.</param>
public sealed record AlbumSummary(long Id, string Key, string AlbumArtist, string Title, int Year, int TrackCount, long DateAddedTicks = 0)
{
    /// <summary>Gets how the artist's name is read, in kana, when it starts with a kanji and that is known.</summary>
    public string? ArtistReading { get; init; }

    /// <summary>Gets the formats of the album's songs.</summary>
    public AudioFormats Formats { get; init; }
}
