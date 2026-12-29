namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Something that changes the sound between the file and the device.
/// </summary>
public enum SignalChange
{
    /// <summary>Converted to another sample rate.</summary>
    Resampled,

    /// <summary>More than two channels mixed down to stereo.</summary>
    MixedDown,

    /// <summary>The device takes fewer bits per sample than the file has.</summary>
    FewerBits,

    /// <summary>Made quieter to even out loudness.</summary>
    ReplayGain,

    /// <summary>The volume in Sabtunes is not at full.</summary>
    Volume,

    /// <summary>Mixed by Windows with the sound of other apps, at the sample rate set there.</summary>
    WindowsMixer,
}
