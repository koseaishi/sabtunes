namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Reads an audio file's technical details (codec, bitrate, sample rate) on demand.
/// </summary>
public interface IAudioPropertiesReader
{
    /// <summary>Reads the file's stream properties. Blocking file I/O: call off the UI thread.</summary>
    /// <param name="path">The audio file.</param>
    /// <returns>The properties, or <see langword="null"/> when the file cannot be read.</returns>
    AudioProperties? TryRead(string path);
}
