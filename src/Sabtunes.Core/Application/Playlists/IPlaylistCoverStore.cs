namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Draws square playlist covers and keeps them on disk.
/// </summary>
public interface IPlaylistCoverStore
{
    /// <summary>Gets a playlist's cover, drawing it only when its pictures changed since last time.</summary>
    /// <param name="playlistId">The playlist.</param>
    /// <param name="ownPicture">An image file the user chose, or <see langword="null"/>. When it cannot be read, the
    /// album covers are used.</param>
    /// <param name="albumKeys">The albums to take covers from, the most important first. Albums without a cover,
    /// and covers that look the same as an earlier one, are skipped.</param>
    /// <returns>The image's path, or <see langword="null"/> when there is no picture or it could not be drawn.</returns>
    string? GetOrCreate(long playlistId, string? ownPicture, IReadOnlyList<string> albumKeys);

    /// <summary>Deletes a playlist's cover, if it has one.</summary>
    /// <param name="playlistId">The playlist.</param>
    void Delete(long playlistId);
}
