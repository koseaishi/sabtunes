namespace Sabtunes.App.Services;

/// <summary>
/// File dialogs and file access for importing and exporting playlists.
/// </summary>
public interface IPlaylistFiles
{
    /// <summary>Asks for playlist files to import.</summary>
    /// <returns>The chosen paths; empty when cancelled.</returns>
    IReadOnlyList<string> PickFilesToImport();

    /// <summary>Asks where to export a playlist.</summary>
    /// <param name="suggestedName">The file name to suggest, without extension.</param>
    /// <returns>The chosen path, or <see langword="null"/> when cancelled.</returns>
    string? PickExportPath(string suggestedName);

    /// <summary>Reads a playlist file.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Its text.</returns>
    Task<string> ReadAsync(string path);

    /// <summary>Writes a playlist file as UTF-8.</summary>
    /// <param name="path">The file.</param>
    /// <param name="content">The text.</param>
    /// <returns>A task that completes once written.</returns>
    Task WriteAsync(string path, string content);
}
