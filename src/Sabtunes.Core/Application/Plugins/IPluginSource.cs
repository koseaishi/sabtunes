using Sabtunes.Plugins;

namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// Finds plugins and loads their code.
/// </summary>
/// <remarks>Blocking file I/O: call from a background thread.</remarks>
public interface IPluginSource
{
    /// <summary>Gets the folder where users put plugins of their own. It may not exist.</summary>
    string UserFolder { get; }

    /// <summary>Finds the installed plugins without running any of their code.</summary>
    /// <returns>The plugins, by name; each id once.</returns>
    IReadOnlyList<InstalledPlugin> Find();

    /// <summary>Loads a plugin's DLL.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <returns>Creates the plugin; call it on the UI thread.</returns>
    /// <exception cref="PluginLoadException">The DLL is missing, damaged or holds no plugin.</exception>
    Func<IPlugin> Load(InstalledPlugin plugin);
}
