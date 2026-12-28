using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;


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
