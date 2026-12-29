namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Keeps the track after the current one open and handed to the engine, so that it follows without a gap.
/// </summary>
/// <remarks>Part of <see cref="PlaybackService"/> and used from its thread only.</remarks>
internal sealed class FollowingTrack
{
    private readonly IAudioEngine _engine;
    private readonly TrackOpener _opener;
    private readonly PlayOrder _order;

    // The opened audio that identifies the item in engine events.
    private IAudioTrack? _audio;

    // The item being opened to become the following one.
    private QueueItem? _opening;

    // Bumped when a newer action makes a file still being opened irrelevant.
    private int _version;

    /// <summary>Initializes a new instance of the <see cref="FollowingTrack"/> class.</summary>
    /// <param name="engine">Plays audio.</param>
    /// <param name="opener">Opens files.</param>
    /// <param name="order">Knows what comes after a track that cannot be played.</param>
    public FollowingTrack(IAudioEngine engine, TrackOpener opener, PlayOrder order)
    {
        _engine = engine;
        _opener = opener;
        _order = order;
    }

    /// <summary>Gets the item handed to the engine, if any.</summary>
    public QueueItem? Item { get; private set; }

    /// <summary>Tells whether an item is handed to the engine or about to be.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when nothing has to be done for it.</returns>
    public bool IsPrepared(QueueItem item) => item == Item || item == _opening;

    /// <summary>
    /// Takes the queued track back from the engine if it has not started. Returns it if it has: the engine is already
    /// playing into it (the handoff window, or paused right at the end), so it must stay in the queue.
    /// </summary>
    /// <returns>The track that has started, or <see langword="null"/>.</returns>
    public QueueItem? Withdraw()
    {
        if (Item is not null && !_engine.ClearNext())
        {
            return Item;
        }

        Item = null;
        _audio = null;
        return null;
    }

    /// <summary>Gives out the item when it is the one the engine went on to.</summary>
    /// <param name="audio">The opened track the engine reports as now playing.</param>
    /// <returns>The item, or <see langword="null"/> when the engine plays something else.</returns>
    public QueueItem? Take(IAudioTrack audio)
    {
        if (!ReferenceEquals(audio, _audio))
        {
            return null;
        }

        var item = Item;
        Item = null;
        _audio = null;
        return item;
    }

    /// <summary>Drops a file still being opened. A track the engine holds stays.</summary>
    public void CancelOpening()
    {
        _version++;
        _opening = null;
    }

    /// <summary>Starts over after the engine let go of its tracks.</summary>
    public void Forget()
    {
        CancelOpening();
        Item = null;
        _audio = null;
    }

    /// <summary>Opens a track, or the first playable one after it, and hands it to the engine.</summary>
    /// <param name="first">The track that should follow, or <see langword="null"/> for none.</param>
    /// <param name="attempts">How many tracks to try, as a repeating queue never ends.</param>
    /// <returns>A task that completes once the track is ready.</returns>
    public async Task PrepareAsync(QueueItem? first, int attempts)
    {
        var version = ++_version;
        for (var candidate = first; candidate is not null && attempts > 0; candidate = _order.SkipTarget(candidate), attempts--)
        {
            _opening = candidate;
            var audio = await _opener.OpenAsync(candidate.Track).ConfigureAwait(true);
            if (version != _version)
            {
                audio?.Dispose();
                return;
            }

            if (audio is null)
            {
                continue;
            }

            _opening = null;
            if (_engine.TryQueueNext(audio))
            {
                Item = candidate;
                _audio = audio;
            }

            // On false the engine is mid-handoff, stopped, or has to change the sample rate first; its TrackAdvanced
            // or PlaybackEnded event decides next.
            return;
        }

        _opening = null;
    }
}
