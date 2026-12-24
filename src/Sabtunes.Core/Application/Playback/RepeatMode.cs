namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// What plays once a track or the queue ends.
/// </summary>
public enum RepeatMode
{
    /// <summary>Playback stops at the end of the queue.</summary>
    Off,

    /// <summary>The queue starts over at its end.</summary>
    All,

    /// <summary>The current track plays again and again; skipping still moves through the queue.</summary>
    One,
}
