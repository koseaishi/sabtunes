using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Sabtunes.Tests.App;

/// <summary>
/// Shows real windows where nobody sees them, and looks inside them.
/// </summary>
internal static class OffScreen
{
    private const double FarAway = -20000;

    public static void Show(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = FarAway;
        window.Top = FarAway;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Show();
    }

    /// <summary>Finishes layout, bindings and everything else the window has queued.</summary>
    public static void Flush(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { });
    }

    public static IEnumerable<T> Descendants<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var nested in Descendants<T>(child))
            {
                yield return nested;
            }
        }
    }
}
