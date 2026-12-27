namespace Sabtunes.Plugins;

/// <summary>
/// The music library, as plugins see it.
/// </summary>
public interface IPluginLibrary
{
    /// <summary>Raised on the UI thread after a scan added, changed or removed songs.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the folders the library is made from.</summary>
    IReadOnlyList<string> MusicFolders { get; }

    /// <summary>Gets every song.</summary>
    /// <param name="cancellationToken">Cancels waiting for them.</param>
    /// <returns>The songs, in no particular order.</returns>
    Task<IReadOnlyList<PluginTrack>> GetTracksAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Asks for a scan of the music folders, after files were added, changed or moved. <see cref="Changed"/> follows
    /// if it finds anything. Works from any thread.
    /// </summary>
    void RequestScan();

    /// <summary>
    /// Shows a picture as the cover of the albums that songs belong to, as "Choose cover image" in the tag editor does. The picture
    /// must stay where it is; the songs' files are not changed.
    /// </summary>
    /// <param name="tracks">Songs of the albums.</param>
    /// <param name="imagePath">The picture.</param>
    /// <returns>A task that completes once the choice is stored.</returns>
    Task SetAlbumCoverAsync(IReadOnlyList<PluginTrack> tracks, string imagePath);
}
