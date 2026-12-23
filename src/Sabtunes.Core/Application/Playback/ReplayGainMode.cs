namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Which ReplayGain value evens out loudness.
/// </summary>
public enum ReplayGainMode
{
    /// <summary>Play files as they are.</summary>
    Off,

    /// <summary>Make every track equally loud.</summary>
    Track,

    /// <summary>Keep loudness differences inside an album; even out albums. Falls back to track gain.</summary>
    Album,
}
