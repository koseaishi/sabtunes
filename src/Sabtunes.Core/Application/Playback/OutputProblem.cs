namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// What keeps the sound from reaching the device.
/// </summary>
/// <param name="Kind">What went wrong.</param>
/// <param name="DeviceName">The device, or empty when Windows has none.</param>
public sealed record OutputProblem(OutputProblemKind Kind, string DeviceName);
