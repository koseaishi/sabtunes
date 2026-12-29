namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// The devices sound can go to. Asking them can take a moment: call off the UI thread.
/// </summary>
public interface IOutputDevices
{
    /// <summary>Raised, on any thread, when a device was connected or removed, or Windows uses another one.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the connected devices.</summary>
    /// <param name="kind">The way to the device; ASIO lists drivers, connected or not.</param>
    /// <returns>The devices.</returns>
    IReadOnlyList<OutputDevice> GetDevices(OutputKind kind);

    /// <summary>Gets the output channels of an ASIO driver, which opens it.</summary>
    /// <param name="driverId">The driver.</param>
    /// <returns>The channels' names; empty when the driver does not open.</returns>
    IReadOnlyList<string> GetChannels(string driverId);

    /// <summary>Opens the settings window that an ASIO driver brings along.</summary>
    /// <param name="driverId">The driver.</param>
    /// <returns><see langword="false"/> when it has none or does not open.</returns>
    bool TryShowDriverPanel(string driverId);
}
