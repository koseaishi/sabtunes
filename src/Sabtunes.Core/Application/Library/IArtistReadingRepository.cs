namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Stores how artists' names are read. The albums come with them (<see cref="Domain.AlbumSummary.ArtistReading"/>).
/// </summary>
/// <remarks>
/// Methods are synchronous and do blocking I/O: call them from a background thread, never the UI thread.
/// </remarks>
public interface IArtistReadingRepository
{
    /// <summary>Stores readings, in place of those the artists had.</summary>
    /// <param name="readings">Each artist's name and its reading in kana.</param>
    void Save(IReadOnlyDictionary<string, string> readings);
}
