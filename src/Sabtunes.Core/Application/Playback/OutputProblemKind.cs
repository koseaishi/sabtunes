namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Why there is no sound.
/// </summary>
public enum OutputProblemKind
{
    /// <summary>The device is not connected.</summary>
    NotConnected,

    /// <summary>The device was removed while it played.</summary>
    Removed,

    /// <summary>Another app has the device.</summary>
    Busy,

    /// <summary>Windows or the device does not let one app have it to itself.</summary>
    ExclusiveRefused,

    /// <summary>The device takes none of the formats Sabtunes can send.</summary>
    FormatRefused,

    /// <summary>The device or its driver failed.</summary>
    Failed,
}
