using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The shuffle button of the open playlist. While that playlist plays it is the player's own shuffle; otherwise it is
/// kept for the next time the playlist is played, and what plays now is left alone.
/// </summary>
public sealed partial class PlaylistShuffle : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback;
    private readonly PlaylistService _playlists;

    // By playlist id: what was picked for playlists that have not been played since.
    private readonly Dictionary<long, bool> _next = [];

    // The playlist started last, and what it put into the queue.
    private long? _startedId;
    private HashSet<QueueItem> _started = [];

    private long? _shownId;
    private HashSet<string> _shownPaths = [];

    [ObservableProperty]
    private bool _isOn;

    public PlaylistShuffle(PlaybackService playback, PlaylistService playlists)
    {
        _playback = playback;
        _playlists = playlists;
        _playback.QueueChanged += OnQueueChanged;
        _playlists.PlaylistsChanged += OnPlaylistsChanged;
        Refresh();
    }

    // Songs may be added to the queue or removed from it meanwhile. For a queue from the last session it is not known where
    // it came from: the same songs, in any order, are taken for this playlist.
    private bool IsShownPlaying => _playback.Queue.Any(_started.Contains)
        ? _shownId == _startedId
        : _shownPaths.Count > 0 && _shownPaths.SetEquals(_playback.Queue.Select(item => item.Track.Path));

    /// <summary>Follows another playlist, or other songs in it.</summary>
    /// <param name="playlistId">The open playlist, or <see langword="null"/> for none.</param>
    /// <param name="tracks">Its songs.</param>
    public void Show(long? playlistId, IEnumerable<Track> tracks)
    {
        _shownId = playlistId;
        _shownPaths = tracks.Select(track => track.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Refresh();
    }

    /// <summary>Plays a playlist from the start, or from a random song when shuffled.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="tracks">Its songs.</param>
    /// <returns>A task that completes once it plays; at once when there are no songs.</returns>
    public Task PlayAllAsync(long playlistId, IReadOnlyList<Track> tracks) =>
        tracks.Count == 0 ? Task.CompletedTask : StartAsync(playlistId, () => _playback.PlayAllAsync(tracks));

    /// <summary>Plays a playlist from one of its songs.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="tracks">Its songs.</param>
    /// <param name="startIndex">The song to start with.</param>
    /// <returns>A task that completes once it plays.</returns>
    public Task PlayFromAsync(long playlistId, IReadOnlyList<Track> tracks, int startIndex) =>
        StartAsync(playlistId, () => _playback.PlayAsync(tracks, startIndex));

    public void Dispose()
    {
        _playback.QueueChanged -= OnQueueChanged;
        _playlists.PlaylistsChanged -= OnPlaylistsChanged;
    }

    // Concurrent: the next file may take a while to open, and the button must not go dead meanwhile.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleAsync()
    {
        if (_shownId is not { } id)
        {
            return Task.CompletedTask;
        }

        if (IsShownPlaying)
        {
            return SetPlayerAsync(!IsOn);
        }

        _next[id] = !IsOn;
        Refresh();
        return Task.CompletedTask;
    }

    // Both calls take effect before their first wait. Waiting for the first one would open the next file of the old queue for
    // nothing, and anything the user starts meanwhile would be replaced by this.
    private Task StartAsync(long playlistId, Func<Task> play)
    {
        var shuffling = _next.Remove(playlistId, out var isOn) ? SetPlayerAsync(isOn) : Task.CompletedTask;
        var playing = play();
        _startedId = playlistId;
        _started = _playback.Queue.ToHashSet();
        Refresh();
        return Task.WhenAll(shuffling, playing);
    }

    private Task SetPlayerAsync(bool isOn) => isOn ? _playback.ShuffleAsync() : _playback.UnshuffleAsync();

    private void Refresh() =>
        IsOn = _shownId is { } id && _next.TryGetValue(id, out var picked) && !IsShownPlaying ? picked : _playback.IsShuffled;

    private void OnQueueChanged(object? sender, EventArgs e) => Refresh();

    // A later playlist can get the id of a deleted one.
    private void OnPlaylistsChanged(object? sender, EventArgs e)
    {
        foreach (var id in _next.Keys.Except(_playlists.Playlists.Select(playlist => playlist.Id)).ToList())
        {
            _next.Remove(id);
        }
    }
}
