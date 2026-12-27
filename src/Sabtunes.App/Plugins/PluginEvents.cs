using Microsoft.Extensions.Logging;

namespace Sabtunes.App.Plugins;

/// <summary>
/// Raises events that plugins listen to.
/// </summary>
internal static partial class PluginEvents
{
    /// <summary>
    /// Calls every handler, even when one fails: a plugin's mistake must not stop what the app was doing.
    /// </summary>
    /// <param name="handlers">The event's handlers.</param>
    /// <param name="sender">Whose event it is.</param>
    /// <param name="logger">The plugin's log.</param>
    public static void Raise(EventHandler? handlers, object sender, ILogger logger)
    {
        foreach (var handler in (handlers?.GetInvocationList() ?? []).Cast<EventHandler>())
        {
            try
            {
                handler(sender, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                LogHandlerFailed(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The plugin failed while handling an event")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception);
}
