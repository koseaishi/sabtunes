using System.Text.Json;
using Sabtunes.Core.Application.Plugins;

namespace Sabtunes.Infrastructure.Plugins;

/// <summary>
/// Reads a plugin's <c>plugin.json</c>.
/// </summary>
internal static class PluginManifestFile
{
    public const string FileName = "plugin.json";

    private const string AssemblyExtension = ".dll";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Reads and checks a manifest.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="JsonException">It is damaged, or a value is missing or not allowed.</exception>
    public static PluginManifest Read(string path)
    {
        var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(path), SerializerOptions)
            ?? throw new JsonException("it is empty");

        // JSON can hold null where the type does not allow it.
        string?[] texts = [manifest.Id, manifest.Name, manifest.Description, manifest.Version, manifest.Assembly];
        if (texts.Any(string.IsNullOrWhiteSpace))
        {
            throw new JsonException("a value is empty");
        }

        // Both become part of a path, so neither may lead out of its folder.
        if (!manifest.Id.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '-'))
        {
            throw new JsonException("the id may only hold lower-case letters, digits and hyphens");
        }

        if (Path.GetFileName(manifest.Assembly) != manifest.Assembly
            || !manifest.Assembly.EndsWith(AssemblyExtension, StringComparison.OrdinalIgnoreCase))
        {
            throw new JsonException("the assembly must be the name of a DLL in the same folder");
        }

        return manifest;
    }
}
