namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// What a <see cref="Waveform"/> knows about each moment of a song.
/// </summary>
public enum SoundChannel
{
    /// <summary>The highest peak of either side.</summary>
    Peak,

    /// <summary>How high the peaks on the left are on average.</summary>
    Left,

    /// <summary>How high the peaks on the right are on average.</summary>
    Right,

    /// <summary>How loud both sides together are on average, which is close to how loud they feel.</summary>
    Loudness,

    /// <summary>How loud the bass is.</summary>
    Bass,

    /// <summary>How loud voices and most instruments are.</summary>
    Middle,

    /// <summary>How loud cymbals and other high sounds are.</summary>
    Treble,
}
