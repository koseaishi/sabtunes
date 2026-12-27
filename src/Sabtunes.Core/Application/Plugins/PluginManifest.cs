namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// What a plugin says about itself in its <c>plugin.json</c>, known without running any of its code.
/// </summary>
public sealed record PluginManifest
{
    /// <summary>Gets the name it is remembered by: lower-case letters, digits and hyphens.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the name shown to the user.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what it does, in a sentence.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the plugin's own version.</summary>
    public required string Version { get; init; }

    /// <summary>Gets the file name of its DLL, beside the manifest.</summary>
    public required string Assembly { get; init; }

    /// <summary>Gets the version of the plugin contract it was made for.</summary>
    public required int ApiVersion { get; init; }
}
