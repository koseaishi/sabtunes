namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// Remembers cover images the user chose by hand, per album folder. Kept apart from the music files, so a
/// chosen cover never changes a folder (which would break seeding torrents, for one).
/// </summary>
public interface ICoverOverrideStore
{
    /// <summary>Finds the image chosen for a folder.</summary>
    /// <param name="folder">A folder holding tracks.</param>
    /// <returns>The image path, or <see langword="null"/> when none was chosen.</returns>
    string? Find(string folder);

    /// <summary>Uses an image as the cover of every track in the given folders.</summary>
    /// <param name="folders">The album's track folders.</param>
    /// <param name="imagePath">The chosen image.</param>
    void Set(IReadOnlyCollection<string> folders, string imagePath);

    /// <summary>Goes back to finding the cover automatically for the given folders.</summary>
    /// <param name="folders">The album's track folders.</param>
    void Clear(IReadOnlyCollection<string> folders);
}
