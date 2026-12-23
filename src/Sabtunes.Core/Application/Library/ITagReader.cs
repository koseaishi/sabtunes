namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Reads tags from audio files.
/// </summary>
public interface ITagReader
{
    /// <summary>
    /// Reads the tags of one audio file.
    /// </summary>
    /// <param name="path">The full file path.</param>
    /// <returns>The raw tags.</returns>
    /// <exception cref="TagReadException">The file is missing, locked, corrupt or not a supported format.</exception>
    TrackTags Read(string path);
}
