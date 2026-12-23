using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Picks the gain to apply to a track.
/// </summary>
public static class ReplayGain
{
    /// <summary>
    /// Gets the gain in dB for a track under the given options.
    /// </summary>
    /// <param name="track">The track.</param>
    /// <param name="options">The playback options.</param>
    /// <returns>The gain in dB; 0 when off or untagged.</returns>
    public static double GetGainDb(Track track, PlaybackOptions options)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(options);

        var tagged = options.ReplayGainMode switch
        {
            ReplayGainMode.Album => track.ReplayGainAlbumDb ?? track.ReplayGainTrackDb,
            ReplayGainMode.Track => track.ReplayGainTrackDb,
            _ => null,
        };

        return tagged is { } gain ? gain + options.PreampDb : 0;
    }
}
