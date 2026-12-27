namespace Sabtunes.Plugins;

/// <summary>
/// Where a plugin's menu entry appears.
/// </summary>
public enum PluginMenu
{
    /// <summary>When right-clicking albums.</summary>
    Albums,

    /// <summary>When right-clicking songs in an album, a playlist or the queue.</summary>
    Tracks,

    /// <summary>As a button beside the plugin on the plugins page, for what concerns no particular song.</summary>
    Plugin,
}
