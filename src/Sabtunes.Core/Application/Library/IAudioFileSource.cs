using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Finds audio files under the library folders.
/// </summary>
public interface IAudioFileSource
{
    /// <summary>
    /// Tells whether a library folder is currently reachable (e.g. an external drive is connected).
    /// </summary>
    /// <param name="root">The full folder path.</param>
    /// <returns><see langword="true"/> when the folder exists.</returns>
    bool IsAvailable(string root);

    /// <summary>
    /// Lists the audio files under a folder, recursively.
    /// </summary>
    /// <param name="root">The full folder path.</param>
    /// <param name="cancellationToken">Stops the enumeration.</param>
    /// <returns>The audio files found.</returns>
    IEnumerable<AudioFileInfo> EnumerateAudioFiles(string root, CancellationToken cancellationToken);

    /// <summary>
    /// Lists the audio files directly in a folder, without its subfolders.
    /// </summary>
    /// <param name="folder">The full folder path.</param>
    /// <param name="cancellationToken">Stops the enumeration.</param>
    /// <returns>The audio files found.</returns>
    IEnumerable<AudioFileInfo> EnumerateFolder(string folder, CancellationToken cancellationToken);
}
