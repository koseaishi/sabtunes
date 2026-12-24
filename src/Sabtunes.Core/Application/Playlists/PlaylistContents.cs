using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// One song in a playlist.
/// </summary>
/// <param name="Position">Its place in the playlist's entry list (missing files keep their places too).</param>
/// <param name="Track">The song.</param>
public sealed record PlaylistEntry(int Position, Track Track);

/// <summary>
/// What a playlist holds right now.
/// </summary>
/// <param name="Entries">The songs found in the library, in order.</param>
/// <param name="MissingPaths">The files of entries no longer in the library, in playlist order.</param>
/// <param name="Stats">Play counts by file path, for the songs played at least once.</param>
public sealed record PlaylistContents(
    IReadOnlyList<PlaylistEntry> Entries,
    IReadOnlyList<string> MissingPaths,
    IReadOnlyDictionary<string, TrackPlayStats> Stats);
