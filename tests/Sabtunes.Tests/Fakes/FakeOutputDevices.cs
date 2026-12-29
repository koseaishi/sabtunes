using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeOutputDevices : IOutputDevices
{
    public event EventHandler? Changed;

    public List<OutputDevice> Devices { get; } = [new("speakers", "Speakers"), new("headphones", "Headphones")];

    public List<OutputDevice> Drivers { get; } = [new("Interface", "Interface"), new("Other", "Other")];

    public List<string> ShownPanels { get; } = [];

    public IReadOnlyList<OutputDevice> GetDevices(OutputKind kind) => kind == OutputKind.Asio ? [.. Drivers] : [.. Devices];

    public IReadOnlyList<string> GetChannels(string driverId) => ["Left", "Right", "Third", "Fourth"];

    public bool TryShowDriverPanel(string driverId)
    {
        ShownPanels.Add(driverId);
        return true;
    }

    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
