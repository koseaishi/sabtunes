namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// A playlist of another music player.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="Paths">The songs in their order.</param>
public sealed record ForeignPlaylist(string Name, IReadOnlyList<string> Paths);
