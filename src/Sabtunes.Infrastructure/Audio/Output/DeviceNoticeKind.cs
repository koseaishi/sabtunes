namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// What happened to a device.
/// </summary>
internal enum DeviceNoticeKind
{
    /// <summary>It can be used now.</summary>
    Connected,

    /// <summary>It was unplugged, turned off, or failed.</summary>
    Gone,

    /// <summary>Windows plays to it from now on.</summary>
    BecameDefault,
}
