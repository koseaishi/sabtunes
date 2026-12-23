namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Playback settings, bound through the options pattern.
/// </summary>
public sealed class PlaybackOptions
{
    /// <summary>Gets or sets the ReplayGain mode.</summary>
    public ReplayGainMode ReplayGainMode { get; set; } = ReplayGainMode.Album;

    /// <summary>Gets or sets extra gain in dB added on top of ReplayGain.</summary>
    public double PreampDb { get; set; }
}
