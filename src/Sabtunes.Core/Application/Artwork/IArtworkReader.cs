namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Finds the cover image for an album.
/// </summary>
public interface IArtworkReader
{
    /// <summary>
    /// Reads the album cover: the track's embedded front cover, else a cover image file in its folder.
    /// </summary>
    /// <param name="trackPath">A track of the album.</param>
    /// <returns>The encoded image bytes, or <see langword="null"/> when the album has no readable cover.</returns>
    byte[]? ReadCover(string trackPath);
}
