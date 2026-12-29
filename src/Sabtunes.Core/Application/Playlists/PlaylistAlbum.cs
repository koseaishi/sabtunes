using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// An album of which a playlist has songs.
/// </summary>
/// <typeparam name="T">What holds the songs.</typeparam>
/// <param name="Summary">The album as far as these songs tell. It has no id: it was not read from the library.</param>
/// <param name="Songs">The playlist's songs from it.</param>
public sealed record PlaylistAlbum<T>(AlbumSummary Summary, IReadOnlyList<T> Songs);
