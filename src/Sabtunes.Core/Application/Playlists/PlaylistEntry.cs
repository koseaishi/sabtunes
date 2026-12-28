using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// One song in a playlist.
/// </summary>
/// <param name="Position">Its place in the playlist's entry list (missing files keep their places too).</param>
/// <param name="Track">The song.</param>
public sealed record PlaylistEntry(int Position, Track Track);
