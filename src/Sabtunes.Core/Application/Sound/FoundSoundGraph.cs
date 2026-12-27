namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// The graph of a song, and where it came from.
/// </summary>
/// <param name="Graph">The graph.</param>
/// <param name="IsNew">Whether the song was measured just now, instead of its graph being kept from before.</param>
public sealed record FoundSoundGraph(SoundGraph Graph, bool IsNew);
