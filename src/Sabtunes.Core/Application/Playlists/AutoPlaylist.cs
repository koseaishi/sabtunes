using Sabtunes.Core.Application.Library;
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
    /// <param name="facts">What else is known about them.</param>
    /// <param name="random">Shuffles the playlists that are.</param>
    /// <returns>The songs.</returns>
    public static IReadOnlyList<Track> Evaluate(
        AutoPlaylistRule rule, IReadOnlyList<Track> tracks, AutoPlaylistFacts facts, Random random)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(random);

        var genres = new LibraryGenres(tracks);
        var fitOf = FindFits(rule.Mood, tracks, facts, genres);
        var hasTags = facts.Tags.Having(rule.Tags);
        var matches = tracks.Where(track => !facts.LeftOut.Contains(track.Path)
            && HasRightTags(track, rule, genres)
            && HasRightHistory(track, rule, facts)
            && hasTags(track.Path)
            && fitOf(track) > 0);
        var count = rule.Limit > 0 ? rule.Limit : int.MaxValue;
        return rule.Order switch
        {
            AutoPlaylistOrder.Mix => new MixPicker(facts, genres, random).Pick(matches, fitOf, count),
            AutoPlaylistOrder.Random => Shuffled(matches, random).Take(count).ToList(),
            _ => Sorted(matches, rule.Order, facts).Take(count).ToList(),
        };
    }

    /// <summary>Tells whether a playlist holds other songs, or in another order, every time it is filled.</summary>
    /// <param name="rule">Its rule.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool IsShuffled(AutoPlaylistRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Order is AutoPlaylistOrder.Random or AutoPlaylistOrder.Mix;
    }

    /// <summary>Tells whether a playlist should be filled again when a song is liked or rated.</summary>
    /// <param name="rule">Its rule.</param>
    /// <returns><see langword="false"/> when ratings do not matter, or it is a mix, which stays as it was made.</returns>
    public static bool FollowsRatings(AutoPlaylistRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return !IsShuffled(rule)
            && (rule.IsLikedOnly || rule.LeastStars > 0 || rule.Order is AutoPlaylistOrder.TopRated or AutoPlaylistOrder.RecentlyLiked);
    }

    // How well each song fits the mood. Comparing with the whole library is work, so each song is looked at once.
    private static Func<Track, double> FindFits(
        SongMood mood, IReadOnlyList<Track> tracks, AutoPlaylistFacts facts, LibraryGenres genres)
    {
        if (mood == SongMood.Any)
        {
            return _ => 1;
        }

        var matcher = new MoodMatcher(mood, genres, facts);
        var fits = tracks.ToDictionary(track => track.Path, matcher.FitOf, StringComparer.OrdinalIgnoreCase);
        return track => fits[track.Path];
    }

    private static bool HasRightTags(Track track, AutoPlaylistRule rule, LibraryGenres genres)
    {
        var artist = rule.Artist.Trim();
        return (rule.YearFrom is not { } from || track.Year >= from)
            && (rule.YearTo is not { } to || (track.Year > 0 && track.Year <= to))
            && track.Format.IsAnyOf(rule.Formats)
            && (artist.Length == 0
                || track.Artist.Contains(artist, StringComparison.OrdinalIgnoreCase)
                || track.AlbumArtist.Contains(artist, StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrWhiteSpace(rule.Genre) || GenreText.Matches(genres.Of(track), rule.Genre));
    }

    private static bool HasRightHistory(Track track, AutoPlaylistRule rule, AutoPlaylistFacts facts)
    {
        var stats = facts.Stats.GetValueOrDefault(track.Path);
        var rating = facts.RatingOf(track);
        return (rule.AddedWithinDays is not { } days || AddedUtc(track, facts) >= facts.NowUtc.AddDays(-days))
            && (!rule.IsLikedOnly || rating.IsLiked)
            && rating.Stars >= rule.LeastStars
            && rule.Plays switch
            {
                PlayHistoryFilter.NeverPlayed => stats is null,
                PlayHistoryFilter.Played => stats is not null,
                PlayHistoryFilter.NotRecently => stats is null || stats.LastPlayedUtc < facts.NowUtc.AddDays(-rule.NotPlayedForDays),
                _ => true,
            };
    }

    private static DateTime AddedUtc(Track track, AutoPlaylistFacts facts) =>
        facts.AlbumAddedUtc.GetValueOrDefault(track.AlbumKey, DateTime.MinValue);

    private static IEnumerable<Track> Sorted(IEnumerable<Track> tracks, AutoPlaylistOrder order, AutoPlaylistFacts facts)
    {
        TrackPlayStats? Stats(Track track) => facts.Stats.GetValueOrDefault(track.Path);
        var names = StringComparer.OrdinalIgnoreCase;
        return order switch
        {
            AutoPlaylistOrder.MostPlayed => tracks
                .OrderByDescending(track => Stats(track)?.PlayCount ?? 0)
                .ThenByDescending(track => Stats(track)?.LastPlayedUtc ?? DateTime.MinValue),
            AutoPlaylistOrder.RecentlyPlayed => tracks
                .OrderByDescending(track => Stats(track)?.LastPlayedUtc ?? DateTime.MinValue),
            AutoPlaylistOrder.TopRated => tracks
                .OrderByDescending(track => facts.RatingOf(track).Stars)
                .ThenByDescending(track => facts.RatingOf(track).LikedUtc ?? DateTime.MinValue),
            AutoPlaylistOrder.RecentlyLiked => tracks
                .OrderByDescending(track => facts.RatingOf(track).LikedUtc ?? DateTime.MinValue),
            AutoPlaylistOrder.Artist => InAlbumOrder(tracks.OrderBy(track => track.AlbumArtist, names)),
            AutoPlaylistOrder.Format => InAlbumOrder(tracks
                .OrderBy(track => AudioFormatNames.RankOf(track.Format))
                .ThenBy(track => track.AlbumArtist, names)),
            _ => tracks
                .OrderByDescending(track => AddedUtc(track, facts))
                .ThenBy(track => track.AlbumKey, StringComparer.Ordinal)
                .ThenBy(track => track.DiscNumber)
                .ThenBy(track => track.TrackNumber),
        };
    }

    private static IEnumerable<Track> InAlbumOrder(IOrderedEnumerable<Track> tracks) => tracks
        .ThenBy(track => track.Year)
        .ThenBy(track => track.Album, StringComparer.OrdinalIgnoreCase)
        .ThenBy(track => track.DiscNumber)
        .ThenBy(track => track.TrackNumber);

    private static Track[] Shuffled(IEnumerable<Track> tracks, Random random)
    {
        var array = tracks.ToArray();
        random.Shuffle(array);
        return array;
    }
}
