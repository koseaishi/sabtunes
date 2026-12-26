namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// Keeps plays until Last.fm has them, so none are lost offline or when the app closes.
/// </summary>
/// <remarks>Blocking database work: call from a background thread.</remarks>
public interface IPendingScrobbles
{
    /// <summary>Adds a play.</summary>
    /// <param name="scrobble">The play.</param>
    void Add(Scrobble scrobble);

    /// <summary>Gets the plays that have waited longest.</summary>
    /// <param name="limit">The most to return.</param>
    /// <returns>The plays, oldest first, by the id to remove them with.</returns>
    IReadOnlyList<(long Id, Scrobble Scrobble)> GetOldest(int limit);

    /// <summary>Removes plays that were sent.</summary>
    /// <param name="ids">Their ids.</param>
    void Remove(IReadOnlyCollection<long> ids);

    /// <summary>Removes every play.</summary>
    void Clear();

    /// <summary>Counts the plays waiting.</summary>
    /// <returns>How many there are.</returns>
    int Count();
}
