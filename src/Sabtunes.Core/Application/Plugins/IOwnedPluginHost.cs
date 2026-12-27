using Sabtunes.Plugins;

namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// A plugin's host, as Sabtunes sees it: it ends with the plugin.
/// </summary>
public interface IOwnedPluginHost : IPluginHost, IDisposable;
