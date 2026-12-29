namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Tells what happened to the device that is playing.
/// </summary>
public sealed class OutputInterruptedEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="OutputInterruptedEventArgs"/> class.</summary>
    /// <param name="interruption">What happened.</param>
    /// <param name="deviceName">The device.</param>
    public OutputInterruptedEventArgs(OutputInterruption interruption, string deviceName)
    {
        Interruption = interruption;
        DeviceName = deviceName;
    }

    /// <summary>Gets what happened.</summary>
    public OutputInterruption Interruption { get; }

    /// <summary>Gets the name of the device.</summary>
    public string DeviceName { get; }

    /// <summary>Tells whether music may go on by itself once the output is opened again.</summary>
    /// <param name="isVolumeFixed">Whether it plays at full volume, which could be painfully loud on another device.</param>
    /// <returns><see langword="false"/> when the user has to press play.</returns>
    public bool MayGoOn(bool isVolumeFixed) => Interruption switch
    {
        OutputInterruption.ReopenNeeded => true,
        OutputInterruption.DeviceMoved => !isVolumeFixed,
        _ => false,
    };
}
