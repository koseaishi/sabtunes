namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// A plugin and how it is doing.
/// </summary>
/// <param name="Plugin">The plugin.</param>
/// <param name="IsRunning">Whether it is turned on and started.</param>
/// <param name="Problem">Why it could not start, or <see langword="null"/>.</param>
public sealed record PluginState(InstalledPlugin Plugin, bool IsRunning, string? Problem);
