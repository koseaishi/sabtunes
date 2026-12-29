using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Sabtunes.App.Services;

/// <summary>
/// <see cref="IDefaultPlayer"/> by what the setup wrote into the registry.
/// </summary>
internal sealed partial class WindowsDefaultPlayer : IDefaultPlayer
{
    private const string FileType = "Sabtunes.AudioFile";
    private const string OpenCommandPath = $@"Software\Classes\{FileType}\shell\open\command";

    // The kind of file that stands for all of them.
    private const string UserChoicePath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.mp3\UserChoice";

    // Windows 10 ignores the part that leads to the app's own page, which came with Windows 11.
    private const string PageForUser = "ms-settings:defaultapps?registeredAppUser=Sabtunes";
    private const string PageForEveryone = "ms-settings:defaultapps?registeredAppMachine=Sabtunes";

    private readonly ILogger<WindowsDefaultPlayer> _logger;

    public WindowsDefaultPlayer(ILogger<WindowsDefaultPlayer> logger)
    {
        _logger = logger;
    }

    public bool CanBecome => (IsRegisteredIn(Registry.CurrentUser) || IsRegisteredIn(Registry.LocalMachine)) && !IsChosen();

    public void OpenWindowsSettings()
    {
        var page = IsRegisteredIn(Registry.CurrentUser) ? PageForUser : PageForEveryone;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(page) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            LogSettingsFailed(ex.Message);
        }
    }

    // A copy that was not installed must not send the user to one that was.
    private static bool IsRegisteredIn(RegistryKey hive)
    {
        using var command = hive.OpenSubKey(OpenCommandPath);
        return Environment.ProcessPath is { } program
            && command?.GetValue("") is string text
            && text.StartsWith($"\"{program}\"", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsChosen()
    {
        using var choice = Registry.CurrentUser.OpenSubKey(UserChoicePath);
        return choice?.GetValue("ProgId") is FileType;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Windows settings did not open: {Reason}")]
    private partial void LogSettingsFailed(string reason);
}
