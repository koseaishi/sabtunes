using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Puts a playlist's songs into another order to look at and play. The playlist itself stays as it is.
/// </summary>
public static class PlaylistOrder
{
    /// <summary>Puts songs in the order a playlist's page shows them.</summary>
    /// <typeparam name="T">What holds the songs.</typeparam>
    /// <param name="items">The songs, in the playlist's own order.</param>
    /// <param name="track">Gets the song.</param>
    /// <param name="view">How the page is shown.</param>
    /// <returns>The songs in that order; album by album when the page shows albums.</returns>
    public static IReadOnlyList<T> Arrange<T>(IReadOnlyList<T> items, Func<T, Track> track, PageView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.ShowsAlbums
            ? FindAlbums(items, track, view.Order).SelectMany(album => album.Songs).ToList()
            : Apply(items, track, view.Order);
    }

    /// <summary>Finds the albums the songs are from.</summary>
    /// <typeparam name="T">What holds the songs.</typeparam>
    /// <param name="items">The songs, in the playlist's own order.</param>
    /// <param name="track">Gets the song.</param>
    /// <param name="order">The order of the albums, or <see langword="null"/> for the one they come up in.</param>
    /// <returns>The albums, sorted like the pages with albums.</returns>
    public static IReadOnlyList<PlaylistAlbum<T>> FindAlbums<T>(IReadOnlyList<T> items, Func<T, Track> track, AlbumSortOrder? order)
    {
        ArgumentNullException.ThrowIfNull(track);

        // Songs know how their own artist is read, and that can be a guest on the album.
        var readings = items.Select(track)
            .Where(song => song.ArtistReading is not null)
            .DistinctBy(song => song.Artist, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(song => song.Artist, song => song.ArtistReading, StringComparer.OrdinalIgnoreCase);
        var albums = items
            .GroupBy(item => track(item).AlbumKey, StringComparer.Ordinal)
            .Select(songs => new PlaylistAlbum<T>(
                Summarize(songs.Key, songs.Select(track).ToList(), readings),
                order is null ? songs.ToList() : songs.OrderBy(song => track(song).DiscNumber).ThenBy(song => track(song).TrackNumber).ToList()))
            .ToList();
        return order is { } sorting ? AlbumQuery.Apply(albums, album => album.Summary, "", sorting) : albums;
    }

    /// <summary>Sorts songs by the artist shown with them, by year or by format, and what is equal then by album.</summary>
    /// <typeparam name="T">What holds the songs.</typeparam>
    /// <param name="items">The songs, in the playlist's own order.</param>
    /// <param name="track">Gets the song.</param>
    /// <param name="order">The order, or <see langword="null"/> for the playlist's own.</param>
    /// <returns>The songs in that order.</returns>
    public static IReadOnlyList<T> Apply<T>(IReadOnlyList<T> items, Func<T, Track> track, AlbumSortOrder? order)
    {
        ArgumentNullException.ThrowIfNull(track);

        var text = AlbumQuery.CreateNameComparer();
        string Name(T item) => track(item).ArtistReading ?? AlbumQuery.WithoutArticle(track(item).Artist);
        int Year(T item) => track(item).Year;
        bool HasNoYear(T item) => Year(item) == 0;
        var sorted = order switch
        {
            AlbumSortOrder.Artist => items.OrderBy(Name, text).ThenBy(Year),
            AlbumSortOrder.ArtistDescending => items.OrderByDescending(Name, text).ThenBy(Year),
            AlbumSortOrder.YearOldest => items.OrderBy(HasNoYear).ThenBy(Year),
            AlbumSortOrder.YearNewest => items.OrderBy(HasNoYear).ThenByDescending(Year),
            AlbumSortOrder.Format => items.OrderBy(item => AudioFormatNames.RankOf(track(item).Format)).ThenBy(Name, text).ThenBy(Year),
            _ => null,
        };
        return sorted?
            .ThenBy(item => track(item).AlbumArtist, text)
            .ThenBy(item => track(item).Album, text)
            .ThenBy(item => track(item).DiscNumber)
            .ThenBy(item => track(item).TrackNumber)
            .ToList() ?? items;
    }

    private static AlbumSummary Summarize(string key, List<Track> songs, Dictionary<string, string?> readings)
    {
        var first = songs[0];
        return new AlbumSummary(Id: 0, key, first.AlbumArtist, first.Album, songs.Max(song => song.Year), songs.Count)
        {
            ArtistReading = readings.GetValueOrDefault(first.AlbumArtist),
            Formats = songs.Aggregate(AudioFormats.None, (formats, song) => formats | song.Format),
        };
    }
}
