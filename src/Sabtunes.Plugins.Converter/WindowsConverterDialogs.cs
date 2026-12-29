using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// The dialogs, the Explorer and the browser of Windows.
/// </summary>
/// <param name="logger">The plugin's log.</param>
internal sealed partial class WindowsConverterDialogs(ILogger logger) : IConverterDialogs
{
    private const string DownloadPage = "https://ffmpeg.org/download.html";

    private readonly ILogger _logger = logger;

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public string? PickFfmpeg()
    {
        var dialog = new OpenFileDialog { Filter = $"FFmpeg|{FfmpegLocator.ConverterFile}" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public void ShowFolder(string folder)
    {
        // Nothing was converted yet.
        if (Directory.Exists(folder))
        {
            Open(folder);
        }
    }

    public void CopyText(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (ExternalException ex)
        {
            // Another program is using the clipboard.
            LogNotCopied(ex.Message);
        }
    }

    public void ShowDownloadPage() => Open(DownloadPage);

    private void Open(string target)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            LogNotOpened(target, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The commands could not be copied: {Reason}")]
    private partial void LogNotCopied(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows did not open {Target}: {Reason}")]
    private partial void LogNotOpened(string target, string reason);
}
