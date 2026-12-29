using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Applies the library's tag rules to turn raw tags into a <see cref="Track"/>.
/// </summary>
public static class TrackFactory
{
    /// <summary>
    /// Creates a track from a scanned file and its raw tags.
    /// </summary>
    /// <param name="file">The file the tags were read from.</param>
    /// <param name="tags">The raw tags.</param>
    /// <returns>The track.</returns>
    public static Track Create(AudioFileInfo file, TrackTags tags)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(tags);

        var artist = Clean(tags.Artist);
        var albumArtist = Clean(tags.AlbumArtist);
        var title = Clean(tags.Title);

        return new Track
        {
            Path = file.Path,
            SizeBytes = file.Stamp.SizeBytes,
            ModifiedUtc = file.Stamp.ModifiedUtc,
            Title = title.Length > 0 ? title : Path.GetFileNameWithoutExtension(file.Path),
            Artist = artist,
            AlbumArtist = albumArtist.Length > 0 ? albumArtist : artist,
            Album = Clean(tags.Album),
            DiscNumber = Math.Max(tags.DiscNumber, 0),
            TrackNumber = Math.Max(tags.TrackNumber, 0),
            Year = Math.Max(tags.Year, 0),
            Genre = Clean(tags.Genre),
            Duration = tags.Duration,
            Format = tags.Format,
            ReplayGainTrackDb = tags.ReplayGainTrackDb,
            ReplayGainAlbumDb = tags.ReplayGainAlbumDb,
        };
    }

    private static string Clean(string value) => value.Trim();
}
