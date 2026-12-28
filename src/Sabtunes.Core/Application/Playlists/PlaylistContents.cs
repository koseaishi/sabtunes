using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// What a playlist holds right now.
/// </summary>
/// <param name="Entries">The songs found in the library, in order.</param>
/// <param name="MissingPaths">The files of entries no longer in the library, in playlist order.</param>
/// <param name="Stats">Play counts by file path, for the songs played at least once.</param>
/// <param name="RemovedCount">How many songs the user took out of an auto-playlist.</param>
public sealed record PlaylistContents(
    IReadOnlyList<PlaylistEntry> Entries,
    IReadOnlyList<string> MissingPaths,
    IReadOnlyDictionary<string, TrackPlayStats> Stats,
    int RemovedCount = 0)
{
    /// <summary>Gets whether another list holds exactly the same: songs, order, tags and play counts.</summary>
    /// <param name="other">The other list.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public bool HasSameContents(PlaylistContents other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Entries.SequenceEqual(other.Entries)
            && MissingPaths.SequenceEqual(other.MissingPaths, StringComparer.Ordinal)
            && RemovedCount == other.RemovedCount
            && Stats.Count == other.Stats.Count
            && Stats.All(played => other.Stats.TryGetValue(played.Key, out var stats) && stats == played.Value);
    }
}
