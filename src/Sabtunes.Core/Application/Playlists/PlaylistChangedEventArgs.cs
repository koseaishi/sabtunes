namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Names the playlist whose songs changed.
/// </summary>
public sealed class PlaylistChangedEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="PlaylistChangedEventArgs"/> class.</summary>
    /// <param name="playlistId">The playlist.</param>
    public PlaylistChangedEventArgs(long playlistId)
    {
        PlaylistId = playlistId;
    }

    /// <summary>Gets the playlist's id.</summary>
    public long PlaylistId { get; }
}
