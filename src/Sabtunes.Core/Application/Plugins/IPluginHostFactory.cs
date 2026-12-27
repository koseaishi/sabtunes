namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// Makes what each plugin may use of Sabtunes.
/// </summary>
public interface IPluginHostFactory
{
    /// <summary>Creates the host of one plugin.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <returns>The host; disposing it takes back everything the plugin added.</returns>
    IOwnedPluginHost Create(PluginManifest plugin);
}
