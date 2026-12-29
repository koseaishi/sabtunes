namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Stores the songs of the albums saved to listen to later, by file path.
/// </summary>
public interface IToListenRepository
{
    /// <summary>Gets the songs.</summary>
    /// <returns>Whether each song was played since it was saved, by path.</returns>
    IReadOnlyDictionary<string, bool> GetSongs();

    /// <summary>Saves songs as not played yet, also those saved before.</summary>
    /// <param name="paths">The songs.</param>
    void Save(IReadOnlyCollection<string> paths);

    /// <summary>Marks a song as played.</summary>
    /// <param name="path">The song.</param>
    /// <returns>Whether that changed anything: it is saved, and was not played yet.</returns>
    bool MarkPlayed(string path);

    /// <summary>Takes songs off again.</summary>
    /// <param name="paths">The songs.</param>
    void Remove(IReadOnlyCollection<string> paths);
}
