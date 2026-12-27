using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.Tests.Fakes;

/// <summary>Plugins that exist only in memory, and a record of what happened to them.</summary>
internal sealed class FakePlugins : IPluginSource, IPluginHostFactory, IDisposable
{
    private readonly List<InstalledPlugin> _installed = [];

    /// <summary>Gets what happened, in order, such as "start a" or "close host a".</summary>
    public List<string> Events { get; } = [];

    /// <summary>Gets the plugins that throw in <see cref="IPlugin.Start"/>.</summary>
    public HashSet<string> FailingToStart { get; } = [];

    /// <summary>Gets the plugins that throw in <see cref="IDisposable.Dispose"/>.</summary>
    public HashSet<string> FailingToStop { get; } = [];

    public void Install(string id, int apiVersion = 1)
    {
        var manifest = new PluginManifest
        {
            Id = id,
            Name = id,
            Description = id,
            Version = "1.0",
            Assembly = id + ".dll",
            ApiVersion = apiVersion,
        };
        _installed.Add(new InstalledPlugin(manifest, @"C:\P\" + id, PluginOrigin.BuiltIn));
    }

    public string UserFolder => "";

    /// <summary>Gets what loading a plugin waits for; open unless a test closes it.</summary>
    public ManualResetEventSlim LoadGate { get; } = new(initialState: true);

    public void Dispose() => LoadGate.Dispose();

    public IReadOnlyList<InstalledPlugin> Find() => _installed;

    public Func<IPlugin> Load(InstalledPlugin plugin)
    {
        LoadGate.Wait(TimeSpan.FromSeconds(5));
        return () => new FakePlugin(this, plugin.Manifest.Id);
    }

    public IOwnedPluginHost Create(PluginManifest plugin) => new FakeHost(this, plugin.Id);

    private sealed class FakePlugin(FakePlugins owner, string id) : IPlugin
    {
        public void Start(IPluginHost host)
        {
            owner.Events.Add($"start {id}");
            if (owner.FailingToStart.Contains(id))
            {
                throw new InvalidOperationException("no luck");
            }
        }

        public void Dispose()
        {
            owner.Events.Add($"stop {id}");
            if (owner.FailingToStop.Contains(id))
            {
                throw new InvalidOperationException("no luck");
            }
        }
    }

    private sealed class FakeHost(FakePlugins owner, string id) : IOwnedPluginHost
    {
        public string DataFolder => "";

        public ILogger Logger => NullLogger.Instance;

        public IPluginLibrary Library => throw new NotSupportedException();

        public IPluginPlayer Player => throw new NotSupportedException();

        public void AddMenuEntry(PluginMenu menu, string title, Func<IReadOnlyList<PluginTrack>, Task> run)
        {
        }

        public IPluginWindow OpenWindow(PluginWindowOptions options, object content) => throw new NotSupportedException();

        public void Dispose() => owner.Events.Add($"close host {id}");
    }
}
