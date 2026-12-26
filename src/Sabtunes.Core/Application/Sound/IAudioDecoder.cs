namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Reads the sound inside music files, without playing it.
/// </summary>
public interface IAudioDecoder
{
    /// <summary>Opens a file for reading. Blocks; call it off the UI thread.</summary>
    /// <param name="path">The audio file.</param>
    /// <returns>The sound, or <see langword="null"/> when the file cannot be read (the reason is logged).</returns>
    IDecodedAudio? TryOpen(string path);
}
