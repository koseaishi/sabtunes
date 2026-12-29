namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// News about a device from Windows.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="EndpointId">The Windows id of the device.</param>
/// <param name="DeviceName">The name of the device.</param>
internal readonly record struct DeviceNotice(DeviceNoticeKind Kind, string EndpointId, string DeviceName);
