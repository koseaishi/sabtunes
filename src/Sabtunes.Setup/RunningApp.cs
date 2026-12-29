using System.ComponentModel;
using System.Diagnostics;

namespace Sabtunes.Setup;

/// <summary>
/// Closes the installed app before its files are replaced or removed.
/// </summary>
internal static class RunningApp
{
    private static readonly TimeSpan CloseTime = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(200);

    /// <summary>Asks the app to close, as its close button does, so that it saves its session.</summary>
    /// <param name="installation">Copies that run from elsewhere stay open.</param>
    /// <returns><see langword="false"/> when it is still open after a while.</returns>
    public static async Task<bool> TryCloseAsync(Installation installation)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(installation.ProgramPath))
            .Where(process => PathOf(process) is { } path && installation.IsInProgramFolder(path))
            .ToList();
        foreach (var process in processes)
        {
            process.CloseMainWindow();
        }

        var waited = Stopwatch.StartNew();
        while (processes.Exists(process => !process.HasExited))
        {
            if (waited.Elapsed > CloseTime)
            {
                return false;
            }

            await Task.Delay(CheckInterval).ConfigureAwait(true);
        }

        return true;
    }

    private static string? PathOf(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // It ended just now, or belongs to another user. If it does use our files, replacing them says so.
            return null;
        }
    }
}
