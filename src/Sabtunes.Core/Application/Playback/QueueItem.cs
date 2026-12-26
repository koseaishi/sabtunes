using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// One entry in the play queue.
/// </summary>
/// <remarks>
/// A class with reference identity on purpose: the same track can be queued twice, and entries keep their
/// identity while others are inserted or removed around them, so playback never depends on shifting indexes.
/// </remarks>
public sealed class QueueItem
{
    /// <summary>Initializes a new instance of the <see cref="QueueItem"/> class.</summary>
    /// <param name="track">The queued track.</param>
    public QueueItem(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        Track = track;
    }

    /// <summary>Gets the queued track, with its tags as they were last read.</summary>
    public Track Track { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether playback started further down the queue and never reached this entry, such
    /// as the first songs of an album played from the middle. It is not part of what was played, but "previous"
    /// still goes back to it.
    /// </summary>
    public bool IsPassedOver { get; internal set; }

    /// <summary>Gets or sets a value indicating whether the entry has been the playing track.</summary>
    internal bool WasStarted { get; set; }
}
