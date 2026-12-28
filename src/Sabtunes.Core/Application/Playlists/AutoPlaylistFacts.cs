using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// What is known about the songs of the library besides their tags.
/// </summary>
public sealed record AutoPlaylistFacts
{
    /// <summary>Gets the current time.</summary>
    public required DateTime NowUtc { get; init; }

    /// <summary>Gets when each album (by album key) was added.</summary>
    public IReadOnlyDictionary<string, DateTime> AlbumAddedUtc { get; init; } = new Dictionary<string, DateTime>();

    /// <summary>Gets play counts by file path.</summary>
    public IReadOnlyDictionary<string, TrackPlayStats> Stats { get; init; } = new Dictionary<string, TrackPlayStats>();

    /// <summary>Gets ratings by file path.</summary>
    public IReadOnlyDictionary<string, SongRating> Ratings { get; init; } = new Dictionary<string, SongRating>();

    /// <summary>Gets what songs sound like by file path, as far as it was measured.</summary>
    public IReadOnlyDictionary<string, SongSound> Sounds { get; init; } = new Dictionary<string, SongSound>();

    /// <summary>Gets the songs' tags.</summary>
    public SongTags Tags { get; init; } = SongTags.None;

    /// <summary>Gets the files of songs that must not be chosen.</summary>
    public IReadOnlySet<string> LeftOut { get; init; } = new HashSet<string>();

    /// <summary>Gets a song's rating.</summary>
    /// <param name="track">The song.</param>
    /// <returns>The rating; <see cref="SongRating.None"/> without one.</returns>
    public SongRating RatingOf(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        return Ratings.GetValueOrDefault(track.Path, SongRating.None);
    }
}
