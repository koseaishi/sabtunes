using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Stores playlists. Entries are file paths, so they survive rescans; a file that is gone simply stops showing.
/// </summary>
public interface IPlaylistRepository
{
    /// <summary>Gets every playlist, in the order they are listed.</summary>
    /// <returns>The playlists.</returns>
    IReadOnlyList<Playlist> GetPlaylists();

    /// <summary>Creates a playlist at the end of the list.</summary>
    /// <param name="name">The name.</param>
    /// <param name="rule">The rule of an auto-playlist, or <see langword="null"/>.</param>
    /// <returns>The new playlist.</returns>
    Playlist Create(string name, AutoPlaylistRule? rule);

    /// <summary>Renames a playlist.</summary>
    /// <param name="id">The playlist.</param>
    /// <param name="name">The new name.</param>
    void Rename(long id, string name);

    /// <summary>Changes an auto-playlist's rule.</summary>
    /// <param name="id">The playlist.</param>
    /// <param name="rule">The rule.</param>
    void SetRule(long id, AutoPlaylistRule rule);

    /// <summary>Changes the picture a playlist is shown with.</summary>
    /// <param name="id">The playlist.</param>
    /// <param name="path">The image file, or <see langword="null"/> for its songs' covers.</param>
    void SetPicture(long id, string? path);

    /// <summary>Puts the playlists in this order.</summary>
    /// <param name="ids">Every playlist's id, in the new order.</param>
    void SetOrder(IReadOnlyList<long> ids);

    /// <summary>Deletes a playlist and its entries.</summary>
    /// <param name="id">The playlist.</param>
    void Delete(long id);

    /// <summary>Gets a playlist's entries in order. A shuffled auto-playlist has the songs that were picked for it.</summary>
    /// <param name="id">The playlist.</param>
    /// <returns>The file paths; the same file may appear more than once.</returns>
    IReadOnlyList<string> GetEntryPaths(long id);

    /// <summary>Replaces a playlist's entries.</summary>
    /// <param name="id">The playlist.</param>
    /// <param name="paths">The file paths, in order.</param>
    void SetEntryPaths(long id, IReadOnlyList<string> paths);

    /// <summary>Gets the songs the user took out of an auto-playlist.</summary>
    /// <param name="id">The playlist.</param>
    /// <returns>The file paths, in no order.</returns>
    IReadOnlyList<string> GetRemovedPaths(long id);

    /// <summary>Remembers that the user took a song out of an auto-playlist.</summary>
    /// <param name="id">The playlist.</param>
    /// <param name="path">The file.</param>
    void AddRemovedPath(long id, string path);

    /// <summary>Forgets which songs the user took out of an auto-playlist.</summary>
    /// <param name="id">The playlist.</param>
    void ClearRemovedPaths(long id);
}
