using System.Windows.Input;
using System.Windows.Threading;

namespace Sabtunes.Tests.App;

/// <summary>
/// Keeps the real keyboard out of a test. A click means something else with Ctrl or Shift held, and whoever is at the
/// computer may be typing while the tests run.
/// </summary>
internal static class TestKeyboard
{
    /// <summary>Waits until no Ctrl, Shift or Alt is held. Call it right before a click.</summary>
    public static void WaitForRelease()
    {
        var deadline = DateTime.UtcNow + LibraryWindow.Timeout;
        while (Keyboard.Modifiers != ModifierKeys.None)
        {
            Assert.True(DateTime.UtcNow < deadline, "Ctrl, Shift or Alt is held on the real keyboard.");
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
