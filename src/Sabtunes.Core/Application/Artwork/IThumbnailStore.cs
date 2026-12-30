namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Stores small pre-sized album thumbnails on disk.
/// </summary>
public interface IThumbnailStore
{
    /// <summary>
    /// Gets where an album's thumbnail lives. The path is derived from the key, so it needs no lookup;
    /// the file may not exist. Go by its content, not its name: see-through covers are PNGs, the others JPEGs.
    /// </summary>
    /// <param name="albumKey">The album key.</param>
    /// <returns>The full thumbnail path.</returns>
    string GetThumbnailPath(string albumKey);

    /// <summary>
    /// Resizes a cover image and saves it as the album's thumbnail, replacing any existing one.
    /// </summary>
    /// <param name="albumKey">The album key.</param>
    /// <param name="imageBytes">The encoded cover image.</param>
    /// <returns>Whether the thumbnail was saved, and if not, why.</returns>
    ThumbnailSaveResult Save(string albumKey, byte[] imageBytes);

    /// <summary>
    /// Deletes an album's thumbnail if it exists.
    /// </summary>
    /// <param name="albumKey">The album key.</param>
    /// <returns><see langword="true"/> when a thumbnail existed and was deleted.</returns>
    bool Delete(string albumKey);
}
