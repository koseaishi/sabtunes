namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// Looks for covers on the internet.
/// </summary>
public interface ICoverArchive
{
    /// <summary>Finds releases that match an album, best first. Not all of them have a cover.</summary>
    /// <param name="artist">The artist; may be empty.</param>
    /// <param name="album">The album title; may be empty.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>The releases.</returns>
    /// <exception cref="CoverArchiveException">The service cannot be reached or is busy.</exception>
    Task<IReadOnlyList<FoundCover>> SearchAsync(string artist, string album, CancellationToken cancellationToken);

    /// <summary>Downloads a release's cover.</summary>
    /// <param name="cover">The release.</param>
    /// <param name="size">How large.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    /// <returns>The picture file's bytes, or <see langword="null"/> when the release has no cover.</returns>
    /// <exception cref="CoverArchiveException">The service cannot be reached or is busy.</exception>
    Task<byte[]?> DownloadAsync(FoundCover cover, CoverSize size, CancellationToken cancellationToken);

    /// <summary>Finds out how large a release's cover is at <see cref="CoverSize.Full"/>, without downloading all of it.</summary>
    /// <param name="cover">The release.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The size, or <see langword="null"/> when it cannot be told.</returns>
    /// <exception cref="CoverArchiveException">The service cannot be reached or is busy.</exception>
    Task<PictureSize?> MeasureAsync(FoundCover cover, CancellationToken cancellationToken);
}
