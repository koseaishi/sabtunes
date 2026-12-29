namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// What happened to the device that is playing.
/// </summary>
public enum OutputInterruption
{
    /// <summary>The device is gone. The engine is silent already.</summary>
    DeviceLost,

    /// <summary>Windows uses another device now, and the output has to be opened there.</summary>
    DeviceMoved,

    /// <summary>The same output has to be opened again: the driver was changed, or the device does not go on.</summary>
    ReopenNeeded,
}
