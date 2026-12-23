using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Stores playlists. Entries are file paths, so they survive rescans; a file that is gone simply stops showing.
/// </summary>
public interface IPlaylistRepository
{
    /// <summary>Gets every playlist, in sidebar order.</summary>
    /// <returns>The playlists.</returns>
    IReadOnlyList<Playlist> GetPlaylists();

    /// <summary>Creates a playlist at the end of the sidebar.</summary>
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

    /// <summary>Puts the playlists in this sidebar order.</summary>
    /// <param name="ids">Every playlist's id, in the new order.</param>
    void SetOrder(IReadOnlyList<long> ids);

    /// <summary>Deletes a playlist and its entries.</summary>
    /// <param name="id">The playlist.</param>
    void Delete(long id);

    /// <summary>Gets a playlist's entries in order.</summary>
    /// <param name="id">The playlist.</param>
    /// <returns>The file paths; the same file may appear more than once.</returns>
    IReadOnlyList<string> GetEntryPaths(long id);

    /// <summary>Replaces a playlist's entries.</summary>
    /// <param name="id">The playlist.</param>
    /// <param name="paths">The file paths, in order.</param>
    void SetEntryPaths(long id, IReadOnlyList<string> paths);
}
