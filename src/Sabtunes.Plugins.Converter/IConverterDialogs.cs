namespace Sabtunes.Plugins.Converter;

/// <summary>
/// What the window asks of Windows.
/// </summary>
internal interface IConverterDialogs
{
    /// <summary>Lets the user pick a folder.</summary>
    /// <param name="title">What it is for.</param>
    /// <returns>The folder, or <see langword="null"/>.</returns>
    string? PickFolder(string title);

    /// <summary>Lets the user say where FFmpeg is.</summary>
    /// <returns>The path of <c>ffmpeg.exe</c>, or <see langword="null"/>.</returns>
    string? PickFfmpeg();

    /// <summary>Shows a folder in the Explorer.</summary>
    /// <param name="folder">The folder.</param>
    void ShowFolder(string folder);

    /// <summary>Puts a text on the clipboard.</summary>
    /// <param name="text">The text.</param>
    void CopyText(string text);

    /// <summary>Opens FFmpeg's download page in the browser.</summary>
    void ShowDownloadPage();
}
