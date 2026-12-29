namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// What was found of another music player.
/// </summary>
/// <param name="Playlists">The playlists with songs, by name.</param>
/// <param name="UnreadableCount">How many more there are that could not be read.</param>
public sealed record ForeignPlaylists(IReadOnlyList<ForeignPlaylist> Playlists, int UnreadableCount);
