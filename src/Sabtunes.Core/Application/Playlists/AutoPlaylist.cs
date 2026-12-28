using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Fills an auto-playlist from its rule. Pure: everything it needs is passed in.
/// </summary>
public static class AutoPlaylist
{
    /// <summary>Picks and orders the songs an auto-playlist holds.</summary>
    /// <param name="rule">The rule.</param>
    /// <param name="tracks">Every song in the library.</param>
    /// <param name="albumAddedUtc">When each album (by album key) was added.</param>
    /// <param name="stats">Play counts by file path.</param>
    /// <param name="nowUtc">The current time.</param>
    /// <param name="random">Shuffles <see cref="AutoPlaylistOrder.Random"/> playlists.</param>
    /// <returns>The songs.</returns>
    public static IReadOnlyList<Track> Evaluate(
        AutoPlaylistRule rule,
        IReadOnlyList<Track> tracks,
        IReadOnlyDictionary<string, DateTime> albumAddedUtc,
        IReadOnlyDictionary<string, TrackPlayStats> stats,
        DateTime nowUtc,
        Random random)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(albumAddedUtc);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(random);

        DateTime Added(Track track) => albumAddedUtc.GetValueOrDefault(track.AlbumKey, DateTime.MinValue);
        TrackPlayStats? Stats(Track track) => stats.GetValueOrDefault(track.Path);

        var artist = rule.Artist.Trim();
        var genre = rule.Genre.Trim();
        var matches = tracks.Where(track =>
            (rule.AddedWithinDays is not { } days || Added(track) >= nowUtc.AddDays(-days))
            && (rule.YearFrom is not { } from || track.Year >= from)
            && (rule.YearTo is not { } to || (track.Year > 0 && track.Year <= to))
            && (artist.Length == 0
                || track.Artist.Contains(artist, StringComparison.OrdinalIgnoreCase)
                || track.AlbumArtist.Contains(artist, StringComparison.OrdinalIgnoreCase))
            && (genre.Length == 0 || track.Genre.Contains(genre, StringComparison.OrdinalIgnoreCase))
            && rule.Plays switch
            {
                PlayHistoryFilter.NeverPlayed => Stats(track) is null,
                PlayHistoryFilter.Played => Stats(track) is not null,
                PlayHistoryFilter.NotRecently => Stats(track) is not { } played
                    || played.LastPlayedUtc < nowUtc.AddDays(-rule.NotPlayedForDays),
                _ => true,
            });

        var ordered = rule.Order == AutoPlaylistOrder.Random ? Shuffled(matches, random) : Sorted(matches, rule.Order, Added, Stats);
        return (rule.Limit > 0 ? ordered.Take(rule.Limit) : ordered).ToList();
    }

    private static IEnumerable<Track> Sorted(
        IEnumerable<Track> tracks, AutoPlaylistOrder order, Func<Track, DateTime> added, Func<Track, TrackPlayStats?> stats)
    {
        var albumOrder = StringComparer.OrdinalIgnoreCase;
        return order switch
        {
            AutoPlaylistOrder.MostPlayed => tracks
                .OrderByDescending(track => stats(track)?.PlayCount ?? 0)
                .ThenByDescending(track => stats(track)?.LastPlayedUtc ?? DateTime.MinValue),
            AutoPlaylistOrder.RecentlyPlayed => tracks
                .OrderByDescending(track => stats(track)?.LastPlayedUtc ?? DateTime.MinValue),
            AutoPlaylistOrder.Artist => tracks
                .OrderBy(track => track.AlbumArtist, albumOrder)
                .ThenBy(track => track.Year)
                .ThenBy(track => track.Album, albumOrder)
                .ThenBy(track => track.DiscNumber)
                .ThenBy(track => track.TrackNumber),
            _ => tracks
                .OrderByDescending(added)
                .ThenBy(track => track.AlbumKey, StringComparer.Ordinal)
                .ThenBy(track => track.DiscNumber)
                .ThenBy(track => track.TrackNumber),
        };
    }

    private static Track[] Shuffled(IEnumerable<Track> tracks, Random random)
    {
        var array = tracks.ToArray();
        random.Shuffle(array);
        return array;
    }
}
