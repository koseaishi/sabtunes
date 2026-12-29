using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Lists devices and ASIO drivers for the user to pick from.
/// </summary>
internal sealed class BassOutputDevices : IOutputDevices, IDisposable
{
    private readonly AsioDrivers _drivers;
    private readonly IDeviceWatcher _watcher;

    public BassOutputDevices(AsioDrivers drivers, IDeviceWatcher watcher)
    {
        _drivers = drivers;
        _watcher = watcher;
        _watcher.Noticed += OnNoticed;
    }

    public event EventHandler? Changed;

    public IReadOnlyList<OutputDevice> GetDevices(OutputKind kind) =>
        kind == OutputKind.Asio
            ? AsioDrivers.GetAll()
            : WindowsDevices.GetAll().Select(device => new OutputDevice(device.Id, device.Name)).ToList();

    public IReadOnlyList<string> GetChannels(string driverId) => _drivers.GetChannels(driverId);

    public bool TryShowDriverPanel(string driverId) => _drivers.TryShowPanel(driverId);

    public void Dispose() => _watcher.Noticed -= OnNoticed;

    private void OnNoticed(DeviceNotice notice) => Changed?.Invoke(this, EventArgs.Empty);
}
