using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.Infrastructure.Plugins;

/// <summary>
/// Plugins as folders holding a <c>plugin.json</c> and a DLL: those that come with Sabtunes, and the user's own.
/// </summary>
internal sealed partial class FolderPluginSource : IPluginSource
{
    private readonly StoragePaths _paths;
    private readonly ILogger<FolderPluginSource> _logger;

    // Turning a plugin off and on again uses the code already loaded.
    private readonly ConcurrentDictionary<string, Type> _loaded = new(StringComparer.OrdinalIgnoreCase);

    public FolderPluginSource(StoragePaths paths, ILogger<FolderPluginSource> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public string UserFolder => _paths.PluginRoot;

    public IReadOnlyList<InstalledPlugin> Find()
    {
        // The built-in ones come first, so nothing in the user's folder can take the place of one of them.
        var found = FindIn(_paths.BuiltInPluginRoot, PluginOrigin.BuiltIn)
            .Concat(FindIn(_paths.PluginRoot, PluginOrigin.AddedByUser));

        var plugins = new Dictionary<string, InstalledPlugin>(StringComparer.Ordinal);
        foreach (var plugin in found)
        {
            if (!plugins.TryAdd(plugin.Manifest.Id, plugin))
            {
                LogDuplicate(plugin.Folder, plugin.Manifest.Id);
            }
        }

        return plugins.Values.OrderBy(plugin => plugin.Manifest.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public Func<IPlugin> Load(InstalledPlugin plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);

        var type = _loaded.GetOrAdd(Path.Join(plugin.Folder, plugin.Manifest.Assembly), LoadType);

        // Only types that are plugins get into the dictionary, and a class always gives an instance.
        // Unwrapped, so a constructor that fails says why.
        return () => (IPlugin)Activator.CreateInstance(
            type, BindingFlags.DoNotWrapExceptions, binder: null, args: null, culture: null)!;
    }

    private static Type LoadType(string assemblyPath)
    {
        if (!File.Exists(assemblyPath))
        {
            throw new PluginLoadException(Phrase.With("{0} is missing.", Path.GetFileName(assemblyPath)));
        }

        try
        {
            var types = new PluginLoadContext(assemblyPath).LoadFromAssemblyPath(assemblyPath).GetExportedTypes()
                .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IPlugin)))
                .ToList();
            return types is [var type] && type.GetConstructor(Type.EmptyTypes) is not null
                ? type
                : throw new PluginLoadException(Phrase.With("{0} does not hold exactly one plugin.", Path.GetFileName(assemblyPath)));
        }
        catch (Exception ex) when (ex is BadImageFormatException or IOException or TypeLoadException or ReflectionTypeLoadException)
        {
            throw new PluginLoadException(Phrase.With("{0} or a file it needs is missing or damaged.", Path.GetFileName(assemblyPath)), ex);
        }
    }

    private List<InstalledPlugin> FindIn(string root, PluginOrigin origin)
    {
        var plugins = new List<InstalledPlugin>();
        foreach (var folder in ListFolders(root))
        {
            var manifestPath = Path.Join(folder, PluginManifestFile.FileName);
            try
            {
                plugins.Add(new InstalledPlugin(PluginManifestFile.Read(manifestPath), folder, origin));
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                LogUnreadable(manifestPath, ex.Message);
            }
        }

        return plugins;
    }

    // A folder that cannot be read must not hide the plugins in the other one.
    private string[] ListFolders(string root)
    {
        try
        {
            return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogUnreadable(root, ex.Message);
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No plugin at {Path}: {Reason}")]
    private partial void LogUnreadable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped the plugin in {Folder}: there already is one called {PluginId}")]
    private partial void LogDuplicate(string folder, string pluginId);
}
