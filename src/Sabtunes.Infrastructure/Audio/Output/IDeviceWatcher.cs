namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Reports devices that come and go.
/// </summary>
internal interface IDeviceWatcher
{
    /// <summary>Raised on a background thread, in the order in which things happened.</summary>
    event Action<DeviceNotice>? Noticed;
}
