namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Where the user wants the sound to go.
/// </summary>
public sealed record OutputChoice
{
    /// <summary>Gets the way to the device.</summary>
    public OutputKind Kind { get; init; }

    /// <summary>Gets the <see cref="OutputDevice.Id"/> of the device, or empty for the one Windows uses.</summary>
    public string DeviceId { get; init; } = "";

    /// <summary>Gets the name of the device, to show it while it is not connected.</summary>
    public string DeviceName { get; init; } = "";

    /// <summary>Gets the first of the two channels to play to, counted from 0. Only for ASIO.</summary>
    public int FirstChannel { get; init; }
}
