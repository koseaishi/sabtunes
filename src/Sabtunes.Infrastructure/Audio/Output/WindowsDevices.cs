using ManagedBass.Wasapi;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Lists the connected output devices.
/// </summary>
internal static class WindowsDevices
{
    public static IReadOnlyList<WindowsDevice> GetAll()
    {
        var devices = new List<WindowsDevice>();
        for (var i = 0; BassWasapi.GetDeviceInfo(i, out var info); i++)
        {
            if (info is { IsInput: false, IsLoopback: false, IsEnabled: true })
            {
                devices.Add(new WindowsDevice(i, info.ID, info.Name, info.IsDefault));
            }
        }

        return devices;
    }

    /// <summary>Finds a connected device.</summary>
    /// <param name="id">Its Windows id, or empty for the one Windows plays to.</param>
    /// <returns>The device, or <see langword="null"/> when it is not connected.</returns>
    public static WindowsDevice? Find(string id) =>
        GetAll().FirstOrDefault(device => id.Length == 0 ? device.IsDefault : device.Id == id);
}
