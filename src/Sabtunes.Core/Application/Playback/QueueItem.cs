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

    /// <summary>Gets the queued track.</summary>
    public Track Track { get; }
}
