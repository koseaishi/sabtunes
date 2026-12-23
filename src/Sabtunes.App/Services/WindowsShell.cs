using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Sabtunes.App.Services;

/// <summary>
/// <see cref="IShell"/> through Explorer.
/// </summary>
public sealed partial class WindowsShell : IShell
{
    private readonly ILogger<WindowsShell> _logger;

    public WindowsShell(ILogger<WindowsShell> logger)
    {
        _logger = logger;
    }

    public void ShowInFolder(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        // Explorer parses "/select," itself, so the path is quoted by hand rather than through ArgumentList.
        var arguments = File.Exists(path)
            ? $"/select,\"{path}\""
            : Path.GetDirectoryName(path) is { } folder && Directory.Exists(folder) ? $"\"{folder}\"" : null;
        if (arguments is null)
        {
            LogNothingToShow(path);
            return;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            LogExplorerFailed(path, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cannot show {Path}: neither it nor its folder exists")]
    private partial void LogNothingToShow(string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Explorer did not open for {Path}: {Reason}")]
    private partial void LogExplorerFailed(string path, string reason);
}
