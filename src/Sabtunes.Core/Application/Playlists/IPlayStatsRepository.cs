using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Stores play counts by file path, apart from the scanned tracks so rescans never reset them.
/// </summary>
public interface IPlayStatsRepository
{
    /// <summary>Counts one play.</summary>
    /// <param name="path">The file.</param>
    /// <param name="playedUtc">When it was played.</param>
    void RecordPlay(string path, DateTime playedUtc);

    /// <summary>Gets the play counts of every song played at least once.</summary>
    /// <returns>Play counts by file path (case-insensitive).</returns>
    IReadOnlyDictionary<string, TrackPlayStats> GetPlayStats();
}
