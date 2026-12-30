using System.Text.Json.Serialization;

namespace Sabtunes.Plugins.NowPlaying;

/// <summary>
/// The envelope Tuna expects around a song.
/// </summary>
/// <param name="Track">The song.</param>
internal sealed record TunaMessage([property: JsonPropertyName("data")] TunaTrack Track);
