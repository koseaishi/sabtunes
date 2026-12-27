namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// Where a plugin came from.
/// </summary>
public enum PluginOrigin
{
    /// <summary>It comes with Sabtunes.</summary>
    BuiltIn,

    /// <summary>The user put it in their plugins folder.</summary>
    AddedByUser,
}
