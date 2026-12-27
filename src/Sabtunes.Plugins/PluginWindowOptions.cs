namespace Sabtunes.Plugins;

/// <summary>
/// How a plugin's window opens.
/// </summary>
/// <param name="Title">The text in its title bar.</param>
/// <param name="Width">Its width, in device-independent pixels.</param>
/// <param name="Height">Its height, in device-independent pixels.</param>
public sealed record PluginWindowOptions(string Title, double Width, double Height);
