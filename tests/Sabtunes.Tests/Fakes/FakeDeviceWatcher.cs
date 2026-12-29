using Sabtunes.Infrastructure.Audio.Output;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeDeviceWatcher : IDeviceWatcher
{
    public event Action<DeviceNotice>? Noticed;

    public void Report(DeviceNoticeKind kind, string endpointId) => Noticed?.Invoke(new DeviceNotice(kind, endpointId, endpointId));
}
