using Sabtunes.Core.Application.Ratings;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Likes songs. The very first one brings the playlist of liked songs with it; if the user deletes that, it stays away.
/// </summary>
/// <remarks>Use it from the UI thread, like the services behind it.</remarks>
public sealed class LikeService
{
    private readonly SongRatingService _ratings;
    private readonly PlaylistService _playlists;

    /// <summary>Initializes a new instance of the <see cref="LikeService"/> class.</summary>
    /// <param name="ratings">The liked songs.</param>
    /// <param name="playlists">The playlists.</param>
    public LikeService(SongRatingService ratings, PlaylistService playlists)
    {
        _ratings = ratings;
        _playlists = playlists;
    }

    /// <summary>Likes songs, or takes that back when all of them are liked already.</summary>
    /// <param name="paths">The files.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public async Task ToggleAsync(IEnumerable<string> paths)
    {
        var isFirst = await _ratings.ToggleLikesAsync(paths).ConfigureAwait(true);
        if (isFirst && !_playlists.Playlists.Any(playlist => playlist.Rule is { IsLikedOnly: true }))
        {
            await _playlists.CreateAsync(AutoPlaylistPreset.LikedSongs.Name, AutoPlaylistPreset.LikedSongs.Rule).ConfigureAwait(true);
        }
    }
}
