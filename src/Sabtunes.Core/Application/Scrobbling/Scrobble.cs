using Sabtunes.Core.Application.Tags;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// One play, as Last.fm wants to know it.
/// </summary>
/// <param name="Artist">The song's main artist.</param>
/// <param name="Title">The song's title.</param>
/// <param name="Album">The album's title; may be empty.</param>
/// <param name="AlbumArtist">The album's main artist; may be empty.</param>
/// <param name="TrackNumber">The song's number, or 0.</param>
/// <param name="Duration">The song's length.</param>
/// <param name="StartedUtc">When it started playing.</param>
public sealed record Scrobble(
    string Artist,
    string Title,
    string Album,
    string AlbumArtist,
    int TrackNumber,
    TimeSpan Duration,
    DateTime StartedUtc)
{
    // Last.fm does not count anything this short.
    private static readonly TimeSpan TooShort = TimeSpan.FromSeconds(30);

    /// <summary>Describes a play of a track.</summary>
    /// <param name="track">The track.</param>
    /// <param name="startedUtc">When it started playing.</param>
    /// <returns>The play, or <see langword="null"/> when Last.fm would not count it.</returns>
    public static Scrobble? TryCreate(Track track, DateTime startedUtc)
    {
        ArgumentNullException.ThrowIfNull(track);

        var artist = FirstOf(track.Artist);
        return artist.Length == 0 || track.Title.Length == 0 || track.Duration <= TooShort
            ? null
            : new Scrobble(artist, track.Title, track.Album, FirstOf(track.AlbumArtist), track.TrackNumber, track.Duration, startedUtc);
    }

    // Last.fm knows artists one by one; "A; B" would become an artist of its own.
    private static string FirstOf(string artists) => TagText.Split(artists).FirstOrDefault("");
}
