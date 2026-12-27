using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.Logging;
using Sabtunes.Plugins;

namespace Sabtunes.Infrastructure.Plugins;

/// <summary>
/// Loads one plugin with the libraries it brought, so two plugins (or a plugin and the app) can use different
/// versions of the same library.
/// </summary>
/// <remarks>Never unloaded: WPF holds on to the types of every window a plugin opened.</remarks>
internal sealed class PluginLoadContext : AssemblyLoadContext
{
    // Must be the app's own copy, even if the plugin brought one: otherwise its IPlugin is a different type from ours.
    private static readonly string?[] SharedAssemblies =
        [typeof(IPlugin).Assembly.GetName().Name, typeof(ILogger).Assembly.GetName().Name];

    private readonly AssemblyDependencyResolver _resolver;

    public PluginLoadContext(string assemblyPath)
        : base(Path.GetFileNameWithoutExtension(assemblyPath))
    {
        _resolver = new AssemblyDependencyResolver(assemblyPath);
    }

    // Null leaves it to the app: its shared libraries and .NET itself.
    protected override Assembly? Load(AssemblyName assemblyName) =>
        !SharedAssemblies.Contains(assemblyName.Name, StringComparer.OrdinalIgnoreCase)
            && _resolver.ResolveAssemblyToPath(assemblyName) is { } path
            ? LoadFromAssemblyPath(path)
            : null;

    protected override nint LoadUnmanagedDll(string unmanagedDllName) =>
        _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is { } path ? LoadUnmanagedDllFromPath(path) : nint.Zero;
}
