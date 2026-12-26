using System.Windows;

namespace Sabtunes.App.Services;

/// <summary>
/// Shows windows that are open already.
/// </summary>
internal static class WindowActivation
{
    /// <summary>Puts a window in front and gives it the keyboard.</summary>
    /// <param name="window">The window.</param>
    public static void BringForward(this Window window)
    {
        // Activating alone leaves a minimized window where it is.
        if (window.WindowState == WindowState.Minimized)
        {
            SystemCommands.RestoreWindow(window);
        }

        window.Activate();
    }
}
