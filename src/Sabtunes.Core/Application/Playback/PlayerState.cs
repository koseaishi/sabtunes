namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Whether the player is producing sound.
/// </summary>
public enum PlayerState
{
    /// <summary>Nothing is loaded.</summary>
    Stopped,

    /// <summary>A track is playing.</summary>
    Playing,

    /// <summary>A track is loaded and paused.</summary>
    Paused,
}
