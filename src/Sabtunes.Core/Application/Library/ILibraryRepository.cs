using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Stores tracks and the precomputed album table.
/// </summary>
/// <remarks>
/// Methods are synchronous and do blocking I/O: call them from a background thread, never the UI thread.
/// </remarks>
public interface ILibraryRepository
{
    /// <summary>Creates or migrates the database.</summary>
    void Initialize();

    /// <summary>Gets the stamp of every stored track, keyed by path (case-insensitive).</summary>
    /// <returns>The stamps.</returns>
    IReadOnlyDictionary<string, FileStamp> GetFileStamps();

    /// <summary>Inserts or updates tracks in one transaction.</summary>
    /// <param name="tracks">The tracks to store.</param>
    void UpsertTracks(IReadOnlyCollection<Track> tracks);

    /// <summary>Removes tracks by path in one transaction.</summary>
    /// <param name="paths">The paths to remove.</param>
    void RemoveTracks(IReadOnlyCollection<string> paths);

    /// <summary>Rebuilds the albums table from the tracks table, keeping existing album ids.</summary>
    /// <param name="nowUtc">The time recorded as "date added" for new albums.</param>
    void RebuildAlbums(DateTime nowUtc);

    /// <summary>Gets all albums sorted by album artist, year and title.</summary>
    /// <returns>The albums.</returns>
    IReadOnlyList<AlbumSummary> GetAlbums();

    /// <summary>Gets every track in the library (for auto-playlists).</summary>
    /// <returns>The tracks, in no particular order.</returns>
    IReadOnlyList<Track> GetAllTracks();

    /// <summary>Gets, per album, the titles and artists of its tracks, for searching.</summary>
    /// <returns>Album id to the track titles and artists, one per line.</returns>
    IReadOnlyDictionary<long, string> GetAlbumTrackText();

    /// <summary>Gets the albums an artist has songs on.</summary>
    /// <param name="artist">The artist, as the songs are tagged.</param>
    /// <returns>The album ids, in no particular order.</returns>
    IReadOnlyList<long> GetAlbumIdsWithSongsBy(string artist);

    /// <summary>Gets an album's tracks in play order (disc, then track number).</summary>
    /// <param name="albumId">The album's database id.</param>
    /// <returns>The tracks; empty when the album does not exist.</returns>
    IReadOnlyList<Track> GetAlbumTracks(long albumId);

    /// <summary>Gets the tracks at the given paths, in the order given; paths not in the library are skipped.</summary>
    /// <param name="paths">The file paths (case-insensitive).</param>
    /// <returns>The tracks found.</returns>
    IReadOnlyList<Track> GetTracksByPath(IReadOnlyList<string> paths);

    /// <summary>Gets albums whose thumbnail is missing or older than their tracks.</summary>
    /// <returns>The albums to process.</returns>
    IReadOnlyList<AlbumArtworkSource> GetAlbumsNeedingArtwork();

    /// <summary>Records that the given albums' artwork is up to date.</summary>
    /// <param name="albums">The processed albums.</param>
    void MarkArtworkChecked(IReadOnlyCollection<AlbumArtworkSource> albums);

    /// <summary>Makes the next artwork pass look at the given albums again, as when their cover changed.</summary>
    /// <param name="albumIds">The albums.</param>
    void ResetArtworkChecked(IReadOnlyCollection<long> albumIds);
}
