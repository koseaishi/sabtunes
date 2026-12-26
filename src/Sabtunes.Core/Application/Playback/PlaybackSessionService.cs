using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Turns the play queue into something that can be saved when the app closes, and back at the next start.
/// </summary>
/// <remarks>Use it from the UI thread, like <see cref="PlaybackService"/>.</remarks>
public sealed class PlaybackSessionService
{
    private readonly PlaybackService _playback;
    private readonly ILibraryRepository _repository;

    /// <summary>Initializes a new instance of the <see cref="PlaybackSessionService"/> class.</summary>
    /// <param name="playback">Owns the queue.</param>
    /// <param name="repository">Finds the queued tracks again.</param>
    public PlaybackSessionService(PlaybackService playback, ILibraryRepository repository)
    {
        _playback = playback;
        _repository = repository;
    }

    /// <summary>Gets the queue and position as they are now.</summary>
    /// <returns>The session, or <see langword="null"/> when nothing is queued.</returns>
    public PlaybackSession? Capture()
    {
        var queue = _playback.Queue;
        if (queue.Count == 0)
        {
            return null;
        }

        var paths = queue.Select(item => item.Track.Path).ToList();
        var currentIndex = _playback.CurrentItem is { } current ? Math.Max(0, IndexOf(queue, current)) : 0;
        var passedOver = Enumerable.Range(0, queue.Count).Where(i => queue[i].IsPassedOver).ToList();
        return new PlaybackSession(paths, currentIndex, _playback.Position.TotalSeconds)
        {
            PassedOver = passedOver,
            OriginalOrder = _playback.GetOriginalOrder(),
        };
    }

    /// <summary>Fills the queue from a saved session, dropping files no longer in the library.</summary>
    /// <param name="session">The session, or <see langword="null"/> when none was saved.</param>
    /// <returns>A task that completes once the queue is filled.</returns>
    public async Task RestoreAsync(PlaybackSession? session)
    {
        if (session is null || session.QueuePaths.Count == 0)
        {
            return;
        }

        var found = await Task.Run(() => _repository.GetTracksByPath(session.QueuePaths)).ConfigureAwait(true);
        var byPath = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in found)
        {
            byPath.TryAdd(track.Path, track);
        }

        var tracks = new List<Track>(session.QueuePaths.Count);
        var savedPassedOver = session.PassedOver.ToHashSet();
        var passedOver = new HashSet<int>();
        var restoredIndexes = new Dictionary<int, int>();
        var currentIndex = -1;
        for (var i = 0; i < session.QueuePaths.Count; i++)
        {
            if (!byPath.TryGetValue(session.QueuePaths[i], out var track))
            {
                continue;
            }

            if (i == session.CurrentIndex)
            {
                currentIndex = tracks.Count;
            }

            if (savedPassedOver.Contains(i))
            {
                passedOver.Add(tracks.Count);
            }

            restoredIndexes[i] = tracks.Count;
            tracks.Add(track);
        }

        var position = currentIndex >= 0 ? TimeSpan.FromSeconds(session.PositionSeconds) : TimeSpan.Zero;
        if (_playback.Restore(tracks, Math.Max(currentIndex, 0), position, passedOver))
        {
            _playback.RestoreOriginalOrder(session.OriginalOrder.Where(restoredIndexes.ContainsKey).Select(i => restoredIndexes[i]));
        }
    }

    /// <summary>Shows queued tracks with the tags the library has now, after a scan.</summary>
    /// <returns>A task that completes once the queue is up to date.</returns>
    public async Task RefreshTracksAsync()
    {
        var paths = _playback.Queue.Select(item => item.Track.Path).ToList();
        if (paths.Count > 0)
        {
            _playback.UpdateTracks(await Task.Run(() => _repository.GetTracksByPath(paths)).ConfigureAwait(true));
        }
    }

    private static int IndexOf(IReadOnlyList<QueueItem> queue, QueueItem item)
    {
        for (var i = 0; i < queue.Count; i++)
        {
            if (queue[i] == item)
            {
                return i;
            }
        }

        return -1;
    }
}
