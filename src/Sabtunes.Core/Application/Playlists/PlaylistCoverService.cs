using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Picks the covers a playlist is shown with.
/// </summary>
public sealed class PlaylistCoverService
{
    private readonly PlaylistService _playlists;
    private readonly IPlaylistCoverStore _store;

    /// <summary>Initializes a new instance of the <see cref="PlaylistCoverService"/> class.</summary>
    /// <param name="playlists">The playlists.</param>
    /// <param name="store">Draws and keeps the covers.</param>
    public PlaylistCoverService(PlaylistService playlists, IPlaylistCoverStore store)
    {
        _playlists = playlists;
        _store = store;
    }

    /// <summary>Gets a playlist's cover for the songs it holds now.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <returns>The image's path, or <see langword="null"/> when it has no picture and none of its songs has a cover.</returns>
    public async Task<string?> GetCoverAsync(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        var contents = await _playlists.GetContentsAsync(playlist).ConfigureAwait(false);
        return await Task.Run(() => _store.GetOrCreate(playlist.Id, playlist.PicturePath, RankAlbums(contents))).ConfigureAwait(false);
    }

    /// <summary>Picks the albums whose covers stand for a playlist.</summary>
    /// <param name="contents">What the playlist holds.</param>
    /// <param name="count">How many at most.</param>
    /// <returns>The album keys, the most important first. Each has a cover of its own.</returns>
    public Task<IReadOnlyList<string>> PickAlbumsAsync(PlaylistContents contents, int count)
    {
        ArgumentNullException.ThrowIfNull(contents);
        return Task.Run(() => _store.PickAlbums(RankAlbums(contents), count));
    }

    /// <summary>Deletes the cover of a playlist that is gone.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <returns>A task that completes once it is deleted.</returns>
    public Task DeleteCoverAsync(long playlistId) => Task.Run(() => _store.Delete(playlistId));

    /// <summary>Orders the albums in a playlist: the one whose songs in it were played most first, then the one with
    /// the most songs, then the one that comes first.</summary>
    /// <param name="contents">What the playlist holds.</param>
    /// <returns>The album keys.</returns>
    public static IReadOnlyList<string> RankAlbums(PlaylistContents contents)
    {
        ArgumentNullException.ThrowIfNull(contents);

        // Both GroupBy and OrderBy keep the playlist's order between equals.
        return contents.Entries.GroupBy(entry => entry.Track.AlbumKey, StringComparer.Ordinal)
            .OrderByDescending(album => CountPlays(album, contents.Stats))
            .ThenByDescending(album => album.Count())
            .Select(album => album.Key)
            .ToList();
    }

    /// <summary>Gets whether a playlist's cover should be looked at again after a song was played.</summary>
    /// <param name="playlist">The playlist.</param>
    /// <returns><see langword="false"/> when plays do not matter: it has its own picture, or its songs are random.</returns>
    public static bool FollowsPlays(Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        // A shuffled playlist holds other songs each time it is read, so its cover would change after every song.
        return playlist.PicturePath is null && (playlist.Rule is not { } rule || !AutoPlaylist.IsShuffled(rule));
    }

    // A song that is in the playlist twice was still played only as often as it was.
    private static long CountPlays(IEnumerable<PlaylistEntry> entries, IReadOnlyDictionary<string, TrackPlayStats> stats) =>
        entries.Select(entry => entry.Track.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Sum(path => stats.TryGetValue(path, out var played) ? (long)played.PlayCount : 0);
}
