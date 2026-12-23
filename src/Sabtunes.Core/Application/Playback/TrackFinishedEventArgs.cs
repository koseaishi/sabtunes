using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// A track that counts as played: it played to its end, or far enough before the user moved on.
/// </summary>
public sealed class TrackFinishedEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="TrackFinishedEventArgs"/> class.</summary>
    /// <param name="track">The track.</param>
    public TrackFinishedEventArgs(Track track)
    {
        ArgumentNullException.ThrowIfNull(track);
        Track = track;
    }

    /// <summary>Gets the track.</summary>
    public Track Track { get; }
}
