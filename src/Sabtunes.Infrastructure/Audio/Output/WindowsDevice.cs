namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// A connected output device as Windows knows it.
/// </summary>
/// <param name="Index">BASSWASAPI's number for it.</param>
/// <param name="Id">The Windows id.</param>
/// <param name="Name">The name Windows shows.</param>
/// <param name="IsDefault">Whether Windows plays to it.</param>
internal sealed record WindowsDevice(int Index, string Id, string Name, bool IsDefault);
