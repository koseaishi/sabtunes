namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Identifies the opened track an <see cref="IAudioEngine"/> event is about.
/// </summary>
public sealed class AudioTrackEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="AudioTrackEventArgs"/> class.</summary>
    /// <param name="track">The track the event is about.</param>
    public AudioTrackEventArgs(IAudioTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        Track = track;
    }

    /// <summary>Gets the track, the same instance that was handed to the engine.</summary>
    public IAudioTrack Track { get; }
}
