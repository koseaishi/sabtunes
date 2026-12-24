namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Decides which queue entry comes after which, with repeat and shuffle taken into account.
/// </summary>
/// <remarks>
/// Shuffling reorders the queue itself, so the queue always shows what really plays next. The order from before
/// is kept to go back to.
/// </remarks>
internal sealed class PlayOrder
{
    private readonly List<QueueItem> _queue;

    // The queue as it was before shuffling. Entries removed since are skipped, added ones are missing.
    private List<QueueItem> _original = [];

    /// <summary>Initializes a new instance of the <see cref="PlayOrder"/> class.</summary>
    /// <param name="queue">The queue, shared with its owner.</param>
    public PlayOrder(List<QueueItem> queue)
    {
        _queue = queue;
    }

    /// <summary>Gets or sets what plays once a track or the queue ends.</summary>
    public RepeatMode Repeat { get; set; }

    /// <summary>Gets a value indicating whether the queue is shuffled.</summary>
    public bool IsShuffled { get; private set; }

    /// <summary>Finds an entry.</summary>
    /// <param name="item">The entry.</param>
    /// <returns>Its index, or -1.</returns>
    public int IndexOf(QueueItem? item) => item is null ? -1 : _queue.IndexOf(item);

    /// <summary>Gets the entry below another, or <see langword="null"/> at the end.</summary>
    /// <param name="item">The entry.</param>
    /// <returns>The entry below it.</returns>
    public QueueItem? ItemAfter(QueueItem? item)
    {
        var index = IndexOf(item);
        return index >= 0 && index + 1 < _queue.Count ? _queue[index + 1] : null;
    }

    /// <summary>Gets the entry above another, or <see langword="null"/> at the start.</summary>
    /// <param name="item">The entry.</param>
    /// <returns>The entry above it.</returns>
    public QueueItem? ItemBefore(QueueItem item)
    {
        var index = IndexOf(item);
        return index > 0 ? _queue[index - 1] : null;
    }

    /// <summary>Gets the first entry from an index on that is not skipped.</summary>
    /// <param name="index">Where to start looking.</param>
    /// <param name="skip">Which entries to pass.</param>
    /// <returns>The entry, or <see langword="null"/> when there is none (the end of the queue).</returns>
    public QueueItem? ItemAtOrAfter(int index, Func<QueueItem, bool> skip) =>
        _queue.Skip(index).FirstOrDefault(item => !skip(item));

    /// <summary>Gets the entry to skip to: the one below, or the first one again when repeating.</summary>
    /// <param name="item">The entry to leave.</param>
    /// <returns>The entry, or <see langword="null"/> when playback ends here.</returns>
    public QueueItem? SkipTarget(QueueItem? item) =>
        ItemAfter(item) ?? (Repeat != RepeatMode.Off && IndexOf(item) >= 0 ? _queue[0] : null);

    /// <summary>Gets the entry that plays by itself once another finishes.</summary>
    /// <param name="item">The entry that finishes.</param>
    /// <returns>The entry, or <see langword="null"/> when playback ends here.</returns>
    public QueueItem? Follower(QueueItem? item) =>
        Repeat == RepeatMode.One && IndexOf(item) >= 0 ? item : SkipTarget(item);

    /// <summary>
    /// Shuffles everything but the anchor and what was played before it. Entries above it that never played join in.
    /// </summary>
    /// <param name="anchor">The entry playing or about to.</param>
    public void Shuffle(QueueItem? anchor)
    {
        IsShuffled = true;
        _original = [.. _queue];

        var anchorIndex = IndexOf(anchor);
        var kept = _queue.Where((item, index) => index == anchorIndex || (index < anchorIndex && item.WasStarted)).ToList();
        var upcoming = _queue.Except(kept).ToArray();
        Random.Shared.Shuffle(upcoming);
        foreach (var item in upcoming)
        {
            item.IsPassedOver = false;
        }

        Replace([.. kept, .. upcoming]);
    }

    /// <summary>Puts the queue back in its original order; playback goes on from the anchor.</summary>
    /// <param name="anchor">The entry playing or about to.</param>
    public void Unshuffle(QueueItem? anchor)
    {
        Replace(InOriginalOrder());
        IsShuffled = false;
        _original = [];

        var anchorIndex = IndexOf(anchor);
        for (var i = 0; i < _queue.Count; i++)
        {
            _queue[i].IsPassedOver = i < anchorIndex && !_queue[i].WasStarted;
        }
    }

    /// <summary>Gets the original order as indexes into the queue; empty when not shuffled.</summary>
    /// <returns>The indexes.</returns>
    public IReadOnlyList<int> GetOriginalOrder()
    {
        if (!IsShuffled)
        {
            return [];
        }

        var indexes = new Dictionary<QueueItem, int>(_queue.Count);
        for (var i = 0; i < _queue.Count; i++)
        {
            indexes[_queue[i]] = i;
        }

        return InOriginalOrder().ConvertAll(item => indexes[item]);
    }

    /// <summary>Takes over the original order of a shuffled queue from the last session.</summary>
    /// <param name="indexes">Indexes into the queue, as <see cref="GetOriginalOrder"/> gave them.</param>
    public void RestoreOriginalOrder(IEnumerable<int> indexes)
    {
        if (IsShuffled)
        {
            _original = indexes.Where(index => index >= 0 && index < _queue.Count).Distinct().Select(index => _queue[index]).ToList();
        }
    }

    // Entries added while shuffled had no original place, so they stay behind the entry they are behind now.
    private List<QueueItem> InOriginalOrder()
    {
        var known = _original.ToHashSet();
        var ordered = _original.Where(_queue.ToHashSet().Contains).ToList();
        for (var i = 0; i < _queue.Count; i++)
        {
            if (!known.Contains(_queue[i]))
            {
                ordered.Insert(i == 0 ? 0 : ordered.IndexOf(_queue[i - 1]) + 1, _queue[i]);
            }
        }

        return ordered;
    }

    private void Replace(List<QueueItem> ordered)
    {
        _queue.Clear();
        _queue.AddRange(ordered);
    }
}
