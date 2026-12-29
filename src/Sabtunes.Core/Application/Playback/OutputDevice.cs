namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// A device or ASIO driver that can play sound.
/// </summary>
/// <param name="Id">Tells it apart from others, also after a restart.</param>
/// <param name="Name">What to call it.</param>
public sealed record OutputDevice(string Id, string Name);
