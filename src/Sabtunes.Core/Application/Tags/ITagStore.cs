namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// Reads and changes the tags stored in music files.
/// </summary>
/// <remarks>Blocking file I/O: call from a background thread.</remarks>
public interface ITagStore
{
    /// <summary>Reads a file's editable tags.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The tags.</returns>
    /// <exception cref="Library.TagReadException">The file is missing, locked, corrupt or not a supported format.</exception>
    FileTags Read(string path);

    /// <summary>
    /// Changes a file's tags. The file is replaced in one step by a changed copy: it is never half-written, and it
    /// can be playing meanwhile.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="edit">The changes.</param>
    /// <exception cref="TagWriteException">The file could not be changed and is as it was.</exception>
    void Write(string path, TagEdit edit);
}
