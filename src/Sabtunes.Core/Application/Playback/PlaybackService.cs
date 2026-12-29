using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// The play queue: what plays now, what plays next, and keeping the following track ready for gapless playback.
/// </summary>
/// <remarks>
/// <para>
/// Thread-affine like <see cref="IAudioEngine"/>: use it from the UI thread only. Unlike other Core services
/// its awaits resume on the calling thread (<c>ConfigureAwait(true)</c>) because its state is not synchronized.
/// </para>
/// <para>
/// Queue entries are tracked by identity (<see cref="QueueItem"/>), never by index: files take a while to open,
/// and the user can reorder the queue meanwhile. Every await is followed by a version check so a slow open
/// that a newer action made irrelevant is dropped.
/// </para>
/// </remarks>
public sealed partial class PlaybackService : IDisposable
{
    // Past this point "previous" restarts the track instead, as most players do.
    private static readonly TimeSpan RestartThreshold = TimeSpan.FromSeconds(3);

    // A track left for another counts as played past half its length or this long (the common scrobbling rule).
    private static readonly TimeSpan PlayedLongEnough = TimeSpan.FromMinutes(4);

    private readonly IAudioEngine _engine;
    private readonly TrackOpener _opener;
    private readonly ILogger<PlaybackService> _logger;
    private readonly List<QueueItem> _queue = [];
    private readonly PlayOrder _order;
    private readonly FollowingTrack _following;

    // The item the user hears (or heard last, once playback ended).
    private QueueItem? _current;

    // The item being opened to replace _current; queue actions anchor on it so they apply to what is coming.
    private QueueItem? _starting;

    // A track that is not open, from the last session or because its output is gone, and where it was stopped.
    private QueueItem? _resumeItem;
    private TimeSpan _resumePosition;

    // Where _starting begins.
    private TimeSpan _startPosition;

    // Bumped when a newer action makes a file still being opened irrelevant.
    private int _startVersion;

    /// <summary>Initializes a new instance of the <see cref="PlaybackService"/> class.</summary>
    /// <param name="engine">Plays audio.</param>
    /// <param name="options">Playback settings.</param>
    /// <param name="logger">The logger.</param>
    public PlaybackService(IAudioEngine engine, IOptions<PlaybackOptions> options, ILogger<PlaybackService> logger)
    {
        ArgumentNullException.ThrowIfNull(options);

        _engine = engine;
        Volume = new PlaybackVolume(engine);
        _opener = new TrackOpener(engine, options.Value, logger);
        _logger = logger;
        _order = new PlayOrder(_queue);
        _following = new FollowingTrack(engine, _opener, _order);

        _engine.TrackAdvanced += OnTrackAdvanced;
        _engine.PlaybackEnded += OnPlaybackEnded;
        _engine.OutputInterrupted += OnOutputInterrupted;
    }

    /// <summary>Raised when a different track becomes current.</summary>
    public event EventHandler? CurrentTrackChanged;

    /// <summary>Raised when the tags of queued tracks changed; which track is current did not.</summary>
    public event EventHandler? TrackDetailsChanged;

    /// <summary>Raised when playing, paused or stopped changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised when entries are added to or removed from the queue.</summary>
    public event EventHandler? QueueChanged;

    /// <summary>Raised when the repeat mode is set.</summary>
    public event EventHandler? RepeatChanged;

    /// <summary>Raised when a track counts as played (for play counts).</summary>
    public event EventHandler<TrackFinishedEventArgs>? TrackFinished;

    /// <summary>Gets the current queue entry, or <see langword="null"/> when nothing has been played.</summary>
    public QueueItem? CurrentItem => _current;

    /// <summary>Gets the current track, or <see langword="null"/> when nothing has been played.</summary>
    public Track? CurrentTrack => _current?.Track;

    /// <summary>Gets the track to skip to, or <see langword="null"/> when there is none.</summary>
    public Track? NextTrack => _order.SkipTarget(Anchor)?.Track;

    /// <summary>Gets the play queue, including tracks already played.</summary>
    public IReadOnlyList<QueueItem> Queue => _queue;

    /// <summary>Gets the playback state.</summary>
    public PlayerState State => _engine.State;

    /// <summary>Gets the position in the current track.</summary>
    public TimeSpan Position =>
        IsResumePending ? _resumePosition
        : _starting is not null && _engine.State == PlayerState.Stopped ? _startPosition
        : _engine.Position;

    /// <summary>Gets the length of the current track.</summary>
    public TimeSpan Duration => IsResumePending && _resumeItem is { } resume ? resume.Track.Duration : _engine.Duration;

    /// <summary>Gets how loud Sabtunes plays.</summary>
    public PlaybackVolume Volume { get; }

    /// <summary>Gets a value indicating whether a track is about to play: its file or the device is being opened.</summary>
    public bool IsStarting => _starting is not null;

    /// <summary>Gets why there is no sound, or <see langword="null"/> when the output is fine or not needed yet.</summary>
    public OutputProblem? OutputProblem { get; private set; }

    /// <summary>Gets the formats of the current track and the output, or <see langword="null"/> when stopped.</summary>
    public SignalPath? Signal => _engine.Signal;

    /// <summary>Measures how loud the music is right now, before the volume is applied.</summary>
    /// <returns>The peaks; silent unless playing.</returns>
    public StereoLevel GetLevel() => _engine.GetLevel();

    /// <summary>Gets what plays once a track or the queue ends.</summary>
    public RepeatMode Repeat => _order.Repeat;

    /// <summary>Gets a value indicating whether the queue is shuffled, and so are the queues played from now on.</summary>
    public bool IsShuffled => _order.IsShuffled;

    // Queue actions apply relative to the track being started if there is one, else the one playing.
    private QueueItem? Anchor => _starting ?? _current;

    // Playback ran off the end of the queue (not paused, not starting, not a restored track waiting for play).
    private bool HasPlaybackEnded => _starting is null && _engine.State == PlayerState.Stopped && !IsResumePending;

    // The restored track is shown as current but only opened when the user presses play.
    private bool IsResumePending =>
        _resumeItem is not null && _resumeItem == _current && _starting is null && _engine.State == PlayerState.Stopped;

    /// <summary>
    /// Puts back the queue from the last session without playing: the current track is shown, and play
    /// starts it where it was stopped. Does nothing once the queue has been used.
    /// </summary>
    /// <param name="tracks">The queue.</param>
    /// <param name="currentIndex">The track that was current.</param>
    /// <param name="position">Where in that track playback was.</param>
    /// <param name="passedOver">The tracks that were <see cref="QueueItem.IsPassedOver"/>, by index.</param>
    /// <returns>Whether the queue was put back.</returns>
    public bool Restore(IReadOnlyList<Track> tracks, int currentIndex, TimeSpan position, IReadOnlySet<int> passedOver)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(passedOver);
        if (tracks.Count == 0 || _queue.Count > 0 || _current is not null || _starting is not null)
        {
            return false;
        }

        _queue.AddRange(tracks.Select(track => new QueueItem(track)));
        var restoredIndex = Math.Clamp(currentIndex, 0, _queue.Count - 1);
        QueueHistory.MarkRestored(_queue, restoredIndex, passedOver);
        _current = _queue[restoredIndex];
        _resumeItem = _current;
        _resumePosition = position < TimeSpan.Zero || position >= _current.Track.Duration ? TimeSpan.Zero : position;
        QueueChanged?.Invoke(this, EventArgs.Empty);
        CurrentTrackChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Takes over the tags of queued tracks that were edited. Playback is not interrupted.</summary>
    /// <param name="tracks">The tracks as they are now.</param>
    public void UpdateTracks(IEnumerable<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        if (QueueHistory.TakeOver(_queue, tracks))
        {
            TrackDetailsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Gets the order from before shuffling, as indexes into <see cref="Queue"/>.</summary>
    /// <returns>The indexes; empty when not shuffled.</returns>
    public IReadOnlyList<int> GetOriginalOrder() => _order.GetOriginalOrder();

    /// <summary>Takes over the order from before shuffling, after <see cref="Restore"/>.</summary>
    /// <param name="indexes">The indexes <see cref="GetOriginalOrder"/> gave.</param>
    public void RestoreOriginalOrder(IEnumerable<int> indexes) => _order.RestoreOriginalOrder(indexes);

    /// <summary>Changes how loudness is evened out, from the playing track on.</summary>
    /// <param name="mode">The new mode.</param>
    public void SetReplayGain(ReplayGainMode mode) => _opener.ChangeMode(mode, _current?.Track, _following.Item?.Track);

    /// <summary>Plays to another output, or opens the same one again. A track that plays goes on where it is.</summary>
    /// <param name="output">Where to play.</param>
    /// <returns>A task that completes once the track goes on, or cannot.</returns>
    public Task ChangeOutputAsync(OutputChoice output)
    {
        var goesOn = _starting is not null || _engine.State == PlayerState.Playing;
        LeaveOutput(output, problem: null);
        return goesOn && _current is { } item ? StartAsync(item) : Task.CompletedTask;
    }

    /// <summary>Changes what plays once a track or the queue ends.</summary>
    /// <param name="mode">The new mode.</param>
    /// <returns>A task that completes once the following track is ready.</returns>
    public Task SetRepeatAsync(RepeatMode mode)
    {
        _order.Repeat = mode;
        RepeatChanged?.Invoke(this, EventArgs.Empty);
        return RefreshFollowingAsync();
    }

    /// <summary>Shuffles what is still to come, and the queues played from now on.</summary>
    /// <returns>A task that completes once the following track is ready.</returns>
    public Task ShuffleAsync()
    {
        if (_order.IsShuffled)
        {
            return Task.CompletedTask;
        }

        _order.Shuffle(TakeAnchor());
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return RefreshFollowingAsync();
    }

    /// <summary>Puts the queue back in the order it had before shuffling and goes on from the playing track.</summary>
    /// <returns>A task that completes once the following track is ready.</returns>
    public Task UnshuffleAsync()
    {
        if (!_order.IsShuffled)
        {
            return Task.CompletedTask;
        }

        _order.Unshuffle(TakeAnchor());
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return RefreshFollowingAsync();
    }

    /// <summary>Replaces the queue and plays it from the start, or from a random track when shuffled.</summary>
    /// <param name="tracks">The new queue.</param>
    /// <returns>A task that completes once playback started (or nothing was playable).</returns>
    public Task PlayAllAsync(IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        return tracks.Count == 0
            ? Task.CompletedTask
            : PlayAsync(tracks, IsShuffled ? Random.Shared.Next(tracks.Count) : 0);
    }

    /// <summary>Replaces the queue and starts playing at the given track; the others are shuffled if shuffle is on.</summary>
    /// <param name="tracks">The new queue.</param>
    /// <param name="startIndex">The track to start with; unplayable tracks are skipped forward.</param>
    /// <returns>A task that completes once playback started (or nothing was playable).</returns>
    public Task PlayAsync(IReadOnlyList<Track> tracks, int startIndex)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(startIndex, tracks.Count);

        _queue.Clear();
        _queue.AddRange(tracks.Select(track => new QueueItem(track)));

        // Known before the file is open, so listeners never see these as part of the queue's past.
        foreach (var item in _queue.Take(startIndex))
        {
            item.IsPassedOver = true;
        }

        var first = _queue[startIndex];
        if (_order.IsShuffled)
        {
            _order.Shuffle(first);
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
        return StartAsync(first);
    }

    /// <summary>Inserts tracks to play next, or plays them if nothing is queued or playback has ended.</summary>
    /// <param name="tracks">The tracks to insert.</param>
    /// <returns>A task that completes once the following track is ready.</returns>
    public Task PlayNextAsync(IReadOnlyList<Track> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        if (tracks.Count == 0)
        {
            return Task.CompletedTask;
        }

        var anchorIndex = _order.IndexOf(TakeAnchor());
        if (anchorIndex < 0)
        {
            return PlayAsync(tracks, 0);
        }

        var inserted = tracks.Select(track => new QueueItem(track)).ToList();
        _queue.InsertRange(anchorIndex + 1, inserted);
        QueueChanged?.Invoke(this, EventArgs.Empty);

        // Playback already ran off the end of the queue: carry on with what was just inserted.
        return HasPlaybackEnded ? StartAsync(inserted[0]) : RefreshFollowingAsync();
    }

    /// <summary>Appends tracks to the queue, or plays them if nothing is playing.</summary>
    /// <param name="tracks">The tracks to append.</param>
    /// <returns>A task that completes once the following track is ready.</returns>
    public Task EnqueueAsync(IReadOnlyList<Track> tracks) => InsertAsync(tracks, _queue.Count);

    /// <summary>
    /// Inserts tracks at a place in the queue (a drop), or plays them if nothing is queued. Never splits the
    /// playing track from a following track the engine is already playing into.
    /// </summary>
    /// <param name="tracks">The tracks to insert.</param>
    /// <param name="index">Where to insert, in the queue as it is now; past the end appends.</param>
    /// <returns>A task that completes once the following track is ready.</returns>
    public Task InsertAsync(IReadOnlyList<Track> tracks, int index)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        if (tracks.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (_order.IndexOf(Anchor) < 0)
        {
            return PlayAsync(tracks, 0);
        }

        var before = _order.ItemAtOrAfter(Math.Clamp(index, 0, _queue.Count), static _ => false);
        if (IsEngineNext(before) && _following.Withdraw() is { } committed)
        {
            before = _order.ItemAfter(committed);
        }

        var inserted = tracks.Select(track => new QueueItem(track)).ToList();
        var insertAt = before is null ? _queue.Count : _order.IndexOf(before);
        _queue.InsertRange(insertAt, inserted);
        QueueChanged?.Invoke(this, EventArgs.Empty);

        // Playback already ran off the end of the queue and this went after it: carry on with it.
        return HasPlaybackEnded && insertAt > _order.IndexOf(_current)
            ? StartAsync(inserted[0])
            : RefreshFollowingAsync();
    }

    /// <summary>
    /// Moves entries to a place in the queue (dragging rows), keeping their order. The playing track, and a
    /// following track the engine is already playing into, stay where they are.
    /// </summary>
    /// <param name="items">Entries of <see cref="Queue"/>.</param>
    /// <param name="index">Where to put them, in the queue as it is now (before moving); past the end appends.</param>
    /// <returns>A task that completes once the following track is ready again.</returns>
    public Task MoveAsync(IReadOnlyList<QueueItem> items, int index)
    {
        ArgumentNullException.ThrowIfNull(items);

        var moving = items
            .Distinct()
            .Where(item => _order.IndexOf(item) >= 0 && item != _current && item != _starting)
            .OrderBy(_order.IndexOf)
            .ToList();
        if (moving.Any(IsEngineNext) && _following.Withdraw() is { } playingInto)
        {
            moving.Remove(playingInto);
        }

        if (moving.Count == 0)
        {
            return RefreshFollowingAsync();
        }

        var movingSet = moving.ToHashSet();
        var before = _order.ItemAtOrAfter(Math.Clamp(index, 0, _queue.Count), movingSet.Contains);
        if (IsEngineNext(before) && _following.Withdraw() is { } committed)
        {
            before = _order.ItemAtOrAfter(_order.IndexOf(committed) + 1, movingSet.Contains);
        }

        _queue.RemoveAll(movingSet.Contains);
        _queue.InsertRange(before is null ? _queue.Count : _order.IndexOf(before), moving);
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return RefreshFollowingAsync();
    }

    /// <summary>Moves entries to play right after the current track, keeping their order.</summary>
    /// <param name="items">Entries of <see cref="Queue"/>.</param>
    /// <returns>A task that completes once the following track is ready again.</returns>
    public Task MoveToNextAsync(IReadOnlyList<QueueItem> items)
    {
        var anchorIndex = _order.IndexOf(Anchor);
        return MoveAsync(items, anchorIndex < 0 ? 0 : anchorIndex + 1);
    }

    /// <summary>Starts playing a queue entry.</summary>
    /// <param name="item">An entry of <see cref="Queue"/>.</param>
    /// <returns>A task that completes once playback started.</returns>
    public Task PlayItemAsync(QueueItem item) => _order.IndexOf(item) >= 0 ? StartAsync(item) : Task.CompletedTask;

    /// <summary>Removes an entry from the queue. The playing track cannot be removed.</summary>
    /// <param name="item">An entry of <see cref="Queue"/>.</param>
    /// <returns>A task that completes once the following track is ready again.</returns>
    public Task RemoveAsync(QueueItem item) => RemoveAsync([item]);

    /// <summary>
    /// Removes entries in one step, so the following track is prepared once. The playing track, a track starting,
    /// and a next track the engine is already playing into stay.
    /// </summary>
    /// <param name="items">The entries to remove.</param>
    /// <returns>A task that completes once the following track is queued again.</returns>
    public Task RemoveAsync(IReadOnlyCollection<QueueItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var removing = items.Where(item => item != _current && item != _starting).ToHashSet();
        if (_following.Item is { } next && removing.Contains(next) && _following.Withdraw() is { } committed)
        {
            removing.Remove(committed);
        }

        if (_queue.RemoveAll(removing.Contains) == 0)
        {
            return Task.CompletedTask;
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
        return RefreshFollowingAsync();
    }

    /// <summary>Removes every entry except the playing track (and a following track already starting).</summary>
    /// <returns>A task that completes once the queued track is cleared.</returns>
    public Task ClearAsync()
    {
        var committedNext = _following.Withdraw();
        var removed = _queue.RemoveAll(item => item != _current && item != _starting && item != committedNext);
        if (removed > 0)
        {
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        // Also when nothing was removed: the following track was taken back above.
        return RefreshFollowingAsync();
    }

    /// <summary>
    /// Removes the tracks already played. Those passed over stay, so "previous" still reaches them.
    /// </summary>
    /// <returns>A task that completes once the following track is ready again.</returns>
    public Task ClearPlayedAsync()
    {
        // Until a track being opened starts, the ones between it and the current one are not known to be passed over.
        var playedEnd = Math.Min(_order.IndexOf(Anchor), _order.IndexOf(_current));
        var played = _queue.Take(playedEnd).Where(item => !item.IsPassedOver).ToList();
        return RemoveAsync(played);
    }

    /// <summary>Pauses, resumes, or restarts the current track after playback ended.</summary>
    /// <returns>A task that completes once the change took effect.</returns>
    public Task TogglePauseAsync()
    {
        if (_starting is not null || _engine.State == PlayerState.Playing)
        {
            Pause();
            return Task.CompletedTask;
        }

        if (_engine.State == PlayerState.Stopped)
        {
            var restart = _order.IndexOf(_current) >= 0 ? _current : _queue.FirstOrDefault();
            return restart is null ? Task.CompletedTask : StartAsync(restart);
        }

        _engine.Resume();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    /// <summary>Pauses. A track that is about to play waits at its start instead.</summary>
    public void Pause()
    {
        if (_starting is { } item)
        {
            _engine.Stop();
            Suspend(item, _startPosition);
        }
        else if (_engine.State == PlayerState.Playing)
        {
            _engine.Pause();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Skips to the next track in the queue.</summary>
    /// <returns>A task that completes once the next track started.</returns>
    public Task NextAsync() => _order.SkipTarget(Anchor) is { } next ? StartAsync(next) : Task.CompletedTask;

    /// <summary>Restarts the current track, or goes to the previous one near the start of a track.</summary>
    /// <returns>A task that completes once the previous track started.</returns>
    public Task PreviousAsync()
    {
        var anchor = Anchor;
        if (anchor is null)
        {
            return Task.CompletedTask;
        }

        var previous = _order.ItemBefore(anchor);
        if (_starting is null && (previous is null || Position > RestartThreshold))
        {
            Seek(TimeSpan.Zero);
            return Task.CompletedTask;
        }

        return previous is null ? Task.CompletedTask : StartAsync(previous);
    }

    /// <summary>Moves the current track to a position.</summary>
    /// <param name="position">The new position.</param>
    public void Seek(TimeSpan position)
    {
        if (IsResumePending)
        {
            _resumePosition = position;
            return;
        }

        _engine.Seek(position);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _engine.TrackAdvanced -= OnTrackAdvanced;
        _engine.PlaybackEnded -= OnPlaybackEnded;
        _engine.OutputInterrupted -= OnOutputInterrupted;
    }

    /// <summary>Moves on to the track the engine already started gaplessly.</summary>
    /// <param name="audio">The opened track the engine reports as now playing.</param>
    internal Task HandleTrackAdvancedAsync(IAudioTrack audio)
    {
        if (_following.Take(audio) is not { } started)
        {
            LogUnexpectedAdvance();
            return Task.CompletedTask;
        }

        RaiseTrackFinished(_current);
        SetCurrent(started);
        CurrentTrackChanged?.Invoke(this, EventArgs.Empty);
        return RefreshFollowingAsync();
    }

    /// <summary>Pauses when the device is gone, so that the music never goes on through another one by surprise.</summary>
    /// <param name="interruption">What happened to the device.</param>
    internal Task HandleOutputInterruptedAsync(OutputInterruptedEventArgs interruption)
    {
        if (interruption.MayGoOn(Volume.IsFixed))
        {
            return ChangeOutputAsync(_engine.Output);
        }

        var isPausing = interruption.Interruption == OutputInterruption.DeviceLost && !HasPlaybackEnded && !IsResumePending;
        LeaveOutput(
            _engine.Output,
            isPausing ? new OutputProblem(OutputProblemKind.Removed, interruption.DeviceName) : OutputProblem);
        return Task.CompletedTask;
    }

    /// <summary>Continues after the engine ran out of audio.</summary>
    internal Task HandlePlaybackEndedAsync()
    {
        // A track the user already left (another one is starting) was counted when they left it.
        if (_starting is null)
        {
            RaiseTrackFinished(_current);
        }

        // Whatever was being prepared for the finished track is no use now.
        _following.Forget();

        // The following track was not ready in time (slow drive, or queued at the last moment): start it now.
        if (_starting is null && _order.Follower(_current) is { } following)
        {
            return StartAsync(following);
        }

        // Nothing follows: other apps can have the device again.
        if (_starting is null)
        {
            _engine.Stop();
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private void RaiseTrackFinished(QueueItem? item)
    {
        if (item is not null)
        {
            TrackFinished?.Invoke(this, new TrackFinishedEventArgs(item.Track));
        }
    }

    // The entry that queue changes go after. If the engine is already playing into the queued track, that track is
    // effectively current; otherwise the queued track is taken back.
    private QueueItem? TakeAnchor() => (_starting is null ? _following.Withdraw() : null) ?? Anchor;

    // Whether the engine holds this entry as the following track; changes around it must take it back first.
    private bool IsEngineNext(QueueItem? item) => item is not null && _starting is null && item == _following.Item;

    // Leaving a track that played long enough still counts it (a stopped engine already reported its end).
    private void CountTrackLeft()
    {
        if (_starting is null && _engine.State != PlayerState.Stopped
            && (_engine.Position >= PlayedLongEnough
                || (_engine.Duration > TimeSpan.Zero && _engine.Position >= _engine.Duration / 2)))
        {
            RaiseTrackFinished(_current);
        }
    }

    private async Task StartAsync(QueueItem item)
    {
        CountTrackLeft();
        var version = ++_startVersion;
        _following.CancelOpening();

        // Any start uses up the restored position: it applies only if the restored track is the one started.
        var position = item == _resumeItem ? _resumePosition : TimeSpan.Zero;
        _resumeItem = null;

        // When repeating, the search for a playable track comes back to where it began: try each once.
        var attemptsLeft = _queue.Count;
        for (var candidate = item; candidate is not null && attemptsLeft > 0; candidate = _order.SkipTarget(candidate), attemptsLeft--)
        {
            _starting = candidate;
            _startPosition = candidate == item ? position : TimeSpan.Zero;
            var audio = await _opener.OpenAsync(candidate.Track).ConfigureAwait(true);
            if (version != _startVersion)
            {
                // A newer start (another click) won; drop this one.
                audio?.Dispose();
                return;
            }

            var outcome = audio is null ? PlayOutcome.TrackFailed : await _engine.PlayAsync(audio, _startPosition).ConfigureAwait(true);
            if (version != _startVersion)
            {
                return;
            }

            if (outcome is PlayOutcome.OutputFailed or PlayOutcome.Superseded)
            {
                // No other track would play either, so this one stays until the output is fine.
                OutputProblem = _engine.OutputProblem;
                Suspend(candidate, _startPosition);
                return;
            }

            if (outcome == PlayOutcome.Started)
            {
                SetStarted(candidate);
                await _following.PrepareAsync(_order.Follower(candidate), _queue.Count).ConfigureAwait(true);
                return;
            }
        }

        _starting = null;
        _current = null;
        _engine.Stop();
        CurrentTrackChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetStarted(QueueItem item)
    {
        OutputProblem = null;

        // The mode may have changed while the device was opening.
        _opener.ApplyGain(item.Track, next: null);
        MakeCurrent(item);
    }

    // Has the engine let go of the device. The track stays, to be started again where it was.
    private void LeaveOutput(OutputChoice output, OutputProblem? problem)
    {
        var item = HasPlaybackEnded ? null : Anchor;
        var position = _starting is null ? Position : _startPosition;
        _engine.UseOutput(output);
        OutputProblem = problem;
        if (item is not null)
        {
            Suspend(item, position);
            return;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    // Shows a track as current without playing it, to go on at the position once the user presses play.
    private void Suspend(QueueItem item, TimeSpan position)
    {
        _startVersion++;
        _resumeItem = item;
        _resumePosition = position;
        MakeCurrent(item);
    }

    private void MakeCurrent(QueueItem item)
    {
        _starting = null;
        _following.Forget();
        SetCurrent(item);
        CurrentTrackChanged?.Invoke(this, EventArgs.Empty);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetCurrent(QueueItem item)
    {
        if (_order.IndexOf(item) is >= 0 and var startedIndex)
        {
            QueueHistory.MarkStarted(_queue, _order.IndexOf(_current), startedIndex);
        }

        _current = item;
    }

    // Makes the engine's queued track match the queue after a change.
    private Task RefreshFollowingAsync()
    {
        if (_starting is not null || _current is null || _engine.State == PlayerState.Stopped)
        {
            // A start in progress queues its own following track; a stopped engine has nothing to follow.
            return Task.CompletedTask;
        }

        var wanted = _order.Follower(_current);
        var isPrepared = wanted is not null && _following.IsPrepared(wanted);

        // When the engine is already playing into the queued track, the TrackAdvanced that follows refreshes again.
        return isPrepared || _following.Withdraw() is not null
            ? Task.CompletedTask
            : _following.PrepareAsync(wanted, _queue.Count);
    }

    private void OnTrackAdvanced(object? sender, AudioTrackEventArgs e) => React(() => HandleTrackAdvancedAsync(e.Track));

    private void OnPlaybackEnded(object? sender, EventArgs e) => React(HandlePlaybackEndedAsync);

    private void OnOutputInterrupted(object? sender, OutputInterruptedEventArgs e) => React(() => HandleOutputInterruptedAsync(e));

    // async void: called by engine event handlers. Errors are logged so a failed preload never takes the app down.
    private async void React(Func<Task> handle)
    {
        try
        {
            await handle().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            LogQueueUpdateFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to prepare the next track")]
    private partial void LogQueueUpdateFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The audio engine advanced to a track the queue did not hand it")]
    private partial void LogUnexpectedAdvance();
}
