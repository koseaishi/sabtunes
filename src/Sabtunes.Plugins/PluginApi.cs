namespace Sabtunes.Plugins;

/// <summary>
/// Which version of this contract Sabtunes offers.
/// </summary>
public static class PluginApi
{
    /// <summary>
    /// Gets the version. It goes up when a change breaks existing plugins; a plugin names the one it was made for in
    /// its <c>plugin.json</c>.
    /// </summary>
    public static int Version => 1;
}
