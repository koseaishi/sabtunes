using Sabtunes.Plugins;

namespace Sabtunes.App.Services;

/// <summary>
/// Opens windows for plugins.
/// </summary>
public interface IPluginWindows
{
    /// <summary>Opens a window in Sabtunes' own style.</summary>
    /// <param name="options">Its title and size.</param>
    /// <param name="content">The WPF element it shows.</param>
    /// <returns>The window.</returns>
    IPluginWindow Open(PluginWindowOptions options, object content);
}
