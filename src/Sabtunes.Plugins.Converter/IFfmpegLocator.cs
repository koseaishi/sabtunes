namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Finds FFmpeg on this computer.
/// </summary>
internal interface IFfmpegLocator
{
    /// <summary>Looks where the user said it is, then where Windows looks for programs. Blocks while it reads folders.</summary>
    /// <param name="chosenPath">The <c>ffmpeg.exe</c> the user picked, if any.</param>
    /// <returns>FFmpeg; <see langword="null"/> when it is not installed.</returns>
    IFfmpeg? Find(string? chosenPath);
}
