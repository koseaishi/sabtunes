namespace Sabtunes.Plugins;

/// <summary>
/// What is playing, as plugins see it.
/// </summary>
public interface IPluginPlayer
{
    /// <summary>Raised on the UI thread when another song becomes current, or its tags change.</summary>
    event EventHandler? TrackChanged;

    /// <summary>Raised on the UI thread when playback starts, pauses or stops.</summary>
    event EventHandler? StateChanged;

    /// <summary>Gets the current song, or <see langword="null"/> when nothing has been played.</summary>
    PluginTrack? CurrentTrack { get; }

    /// <summary>Gets a value indicating whether sound is playing now.</summary>
    bool IsPlaying { get; }

    /// <summary>Gets how far into the current song playback is.</summary>
    TimeSpan Position { get; }
}
