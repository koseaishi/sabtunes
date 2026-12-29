namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// What became of starting a track.
/// </summary>
public enum PlayOutcome
{
    /// <summary>The track plays.</summary>
    Started,

    /// <summary>This track cannot be played; another one may.</summary>
    TrackFailed,

    /// <summary>The device cannot be used, so no track plays; see <see cref="IAudioEngine.OutputProblem"/>.</summary>
    OutputFailed,

    /// <summary>Something newer was asked for while the device was being opened.</summary>
    Superseded,
}
