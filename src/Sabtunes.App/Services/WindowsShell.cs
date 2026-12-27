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

        StartExplorer(path, arguments);
    }

    public void OpenFolder(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogExplorerFailed(path, ex.Message);
            return;
        }

        StartExplorer(path, $"\"{path}\"");
    }

    public bool OpenWebPage(Uri page)
    {
        ArgumentNullException.ThrowIfNull(page);

        // Windows would run a file or a program just as well.
        if (page.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Only https pages are opened.", nameof(page));
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception ex)
        {
            LogBrowserFailed(page.Host, ex.Message);
            return false;
        }
    }

    private void StartExplorer(string path, string arguments)
    {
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "The browser did not open for {Host}: {Reason}")]
    private partial void LogBrowserFailed(string host, string reason);
}
