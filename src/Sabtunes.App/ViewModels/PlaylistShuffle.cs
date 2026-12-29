using System.Globalization;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The shuffle button of the open playlist.
/// </summary>
public sealed class PlaylistShuffle : PageShuffle
{
    private readonly PlaylistService _playlists;

    public PlaylistShuffle(PlaybackService playback, PlaylistService playlists)
        : base(playback)
    {
        _playlists = playlists;
        _playlists.PlaylistsChanged += OnPlaylistsChanged;
    }

    /// <summary>Follows another playlist, or other songs in it.</summary>
    /// <param name="playlistId">The open playlist, or <see langword="null"/> for none.</param>
    /// <param name="tracks">Its songs.</param>
    public void Show(long? playlistId, IEnumerable<Track> tracks) => Show(playlistId is { } id ? PageOf(id) : null, tracks);

    /// <summary>Plays a playlist from the start, or from a random song when shuffled.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="tracks">Its songs.</param>
    /// <returns>A task that completes once it plays; at once when there are no songs.</returns>
    public Task PlayAllAsync(long playlistId, IReadOnlyList<Track> tracks) => PlayAllAsync(PageOf(playlistId), tracks);

    /// <summary>Plays a playlist from one of its songs.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="tracks">Its songs.</param>
    /// <param name="startIndex">The song to start with.</param>
    /// <returns>A task that completes once it plays.</returns>
    public Task PlayFromAsync(long playlistId, IReadOnlyList<Track> tracks, int startIndex) =>
        PlayFromAsync(PageOf(playlistId), tracks, startIndex);

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            _playlists.PlaylistsChanged -= OnPlaylistsChanged;
        }

        base.Dispose(isDisposing);
    }

    private static string PageOf(long playlistId) => playlistId.ToString(CultureInfo.InvariantCulture);

    // A later playlist can get the id of a deleted one.
    private void OnPlaylistsChanged(object? sender, EventArgs e) =>
        ForgetOthers(_playlists.Playlists.Select(playlist => PageOf(playlist.Id)));
}
