using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins;

/// <summary>
/// What a plugin may use of Sabtunes. Use it on the UI thread, except where a method says otherwise.
/// </summary>
public interface IPluginHost
{
    /// <summary>Gets a folder that belongs to this plugin alone, for its settings and downloads. It exists.</summary>
    string DataFolder { get; }

    /// <summary>Gets the log; lines appear in Sabtunes' own log file under the plugin's id.</summary>
    ILogger Logger { get; }

    /// <summary>Gets the music library.</summary>
    IPluginLibrary Library { get; }

    /// <summary>Gets what is playing.</summary>
    IPluginPlayer Player { get; }

    /// <summary>Adds a menu entry. It disappears when the plugin is turned off.</summary>
    /// <param name="menu">Where it appears.</param>
    /// <param name="title">Its text.</param>
    /// <param name="run">
    /// Runs on a click, with the selected songs (an album gives all of its songs; <see cref="PluginMenu.Plugin"/>
    /// gives none). An exception is shown to the user.
    /// </param>
    void AddMenuEntry(PluginMenu menu, string title, Func<IReadOnlyList<PluginTrack>, Task> run);

    /// <summary>
    /// Opens a window in Sabtunes' own style. It closes when the plugin is turned off or the app closes.
    /// </summary>
    /// <param name="options">Its title and size.</param>
    /// <param name="content">The WPF element it shows. Sabtunes' colors and control styles apply to it.</param>
    /// <returns>The window, open.</returns>
    IPluginWindow OpenWindow(PluginWindowOptions options, object content);
}
