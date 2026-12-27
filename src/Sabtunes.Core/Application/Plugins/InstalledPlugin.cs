namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// A plugin found on disk, whether turned on or not.
/// </summary>
/// <param name="Manifest">What it says about itself.</param>
/// <param name="Folder">The folder it is in.</param>
/// <param name="Origin">Where it came from.</param>
public sealed record InstalledPlugin(PluginManifest Manifest, string Folder, PluginOrigin Origin);
