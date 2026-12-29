using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// Saves picked covers. It only ever adds files: nothing in a music folder is replaced or removed.
/// </summary>
public sealed partial class CoverFiles
{
    private const string CoverName = "cover";
    private const string PngExtension = ".png";
    private const string JpegExtension = ".jpg";

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47];

    // The names players look for, Sabtunes among them.
    private static readonly string[] ExistingCovers = (
        from name in new[] { CoverName, "folder", "front", "albumart" }
        from extension in new[] { JpegExtension, ".jpeg", ".jfif", PngExtension, ".webp", ".bmp", ".gif", ".tif", ".tiff" }
        select name + extension).ToArray();

    private readonly string _ownFolder;
    private readonly IPluginLibrary _library;
    private readonly ILogger _logger;

    public CoverFiles(string dataFolder, IPluginLibrary library, ILogger logger)
    {
        _ownFolder = Path.Join(dataFolder, "covers");
        _library = library;
        _logger = logger;
    }

    /// <summary>Tells why a cover cannot be added to an album's folder.</summary>
    /// <param name="album">The album.</param>
    /// <param name="cancellationToken">Stops looking.</param>
    /// <returns>The reason, or <see langword="null"/> when it can.</returns>
    public async Task<string?> FindObstacleAsync(AlbumToCover album, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(album);

        var folders = album.Folders.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ownPaths = album.Tracks.Select(track => track.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tracks = await _library.GetTracksAsync(cancellationToken).ConfigureAwait(false);

        return await Task.Run(
            () =>
            {
                var existing = folders.SelectMany(folder => ExistingCovers.Where(name => File.Exists(Path.Join(folder, name)))).FirstOrDefault();
                if (existing is not null)
                {
                    return CoverPhrase.With("The album's folder already has a {0}, which stays as it is.", existing);
                }

                // A cover there would show on the other albums too.
                return tracks.Any(track => !ownPaths.Contains(track.Path) && folders.Contains(Path.GetDirectoryName(track.Path) ?? ""))
                    ? CoverPhrase.Of("The folder holds songs of other albums too.")
                    : null;
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Keeps a picture in the plugin's own folder.</summary>
    /// <param name="cover">Whose cover it is.</param>
    /// <param name="picture">The picture file's bytes.</param>
    /// <returns>The file.</returns>
    public async Task<string> KeepAsync(FoundCover cover, byte[] picture)
    {
        ArgumentNullException.ThrowIfNull(cover);

        Directory.CreateDirectory(_ownFolder);
        var path = Path.Join(_ownFolder, $"{cover.Id:D}{ExtensionOf(picture)}");
        await File.WriteAllBytesAsync(path, picture).ConfigureAwait(false);
        return path;
    }

    /// <summary>Adds a picture to an album's folders as its cover, for other players to find.</summary>
    /// <param name="album">The album.</param>
    /// <param name="picture">The picture file's bytes.</param>
    /// <returns>Whether every folder has it.</returns>
    public async Task<bool> AddToAlbumFoldersAsync(AlbumToCover album, byte[] picture)
    {
        ArgumentNullException.ThrowIfNull(album);

        var fileName = CoverName + ExtensionOf(picture);
        var isInAll = true;
        foreach (var folder in album.Folders)
        {
            isInAll &= await TryAddAsync(Path.Join(folder, fileName), picture).ConfigureAwait(false);
        }

        return isInAll;
    }

    // Written under a name of its own first: a full disk or a lost drive must not leave half a picture as the cover.
    private async Task<bool> TryAddAsync(string path, byte[] picture)
    {
        var unfinished = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllBytesAsync(unfinished, picture).ConfigureAwait(false);

            // Fails rather than replace a file that is there already.
            File.Move(unfinished, path, overwrite: false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotAdded(ex.Message);
            DeleteUnfinished(unfinished);
            return false;
        }
    }

    private void DeleteUnfinished(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotAdded(ex.Message);
        }
    }

    private static string ExtensionOf(byte[] picture) =>
        picture.AsSpan().StartsWith(PngSignature) ? PngExtension : JpegExtension;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The cover was not added to the album's folder: {Reason}")]
    private partial void LogNotAdded(string reason);
}
