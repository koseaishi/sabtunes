using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Plugins;

namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// Turns plugins on and off and remembers the choice. A plugin that fails is reported and left off; starting and
/// stopping it never takes the app or another plugin down.
/// </summary>
/// <remarks>UI-thread-affine: call it there. Plugins start and stop on the UI thread.</remarks>
public sealed partial class PluginService : IDisposable
{
    private const string OtherVersionProblem = "Made for another version of Sabtunes.";

    private readonly IPluginSource _source;
    private readonly IPluginHostFactory _hosts;
    private readonly UserSettingsService _settings;
    private readonly ILogger<PluginService> _logger;
    private readonly Dictionary<string, RunningPlugin> _running = new(StringComparer.Ordinal);

    // What the user wants on, which is ahead of what runs while a plugin is loading.
    private readonly HashSet<string> _wanted = new(StringComparer.Ordinal);
    private List<PluginState> _plugins = [];
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="PluginService"/> class.</summary>
    /// <param name="source">Finds and loads plugins.</param>
    /// <param name="hosts">Makes what plugins may use.</param>
    /// <param name="settings">Remembers which plugins are on.</param>
    /// <param name="logger">The logger.</param>
    public PluginService(
        IPluginSource source, IPluginHostFactory hosts, UserSettingsService settings, ILogger<PluginService> logger)
    {
        _source = source;
        _hosts = hosts;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Raised when plugins were found, started, stopped or failed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the installed plugins, by name. Empty until <see cref="StartAsync"/> has looked for them.</summary>
    public IReadOnlyList<PluginState> Plugins => _plugins;

    /// <summary>Finds the installed plugins and starts those that are turned on.</summary>
    /// <returns>A task that completes once they run or failed.</returns>
    public async Task StartAsync()
    {
        var (found, enabledIds) = await Task.Run(() => (_source.Find(), _settings.Current.EnabledPlugins)).ConfigureAwait(true);
        _wanted.UnionWith(enabledIds);
        _plugins = found.Select(plugin => new PluginState(plugin, IsRunning: false, Problem: null)).ToList();
        Changed?.Invoke(this, EventArgs.Empty);

        foreach (var plugin in found)
        {
            // Asked one at a time: the user may turn one off while those before it load.
            if (_wanted.Contains(plugin.Manifest.Id))
            {
                await StartPluginAsync(plugin).ConfigureAwait(true);
            }
        }
    }

    /// <summary>Starts a plugin, now and with every start of the app. One that fails is not started again.</summary>
    /// <param name="id">The plugin's id.</param>
    /// <returns>A task that completes once it runs or failed; see <see cref="Plugins"/>.</returns>
    public async Task TurnOnAsync(string id)
    {
        if (_plugins.Find(state => state.Plugin.Manifest.Id == id) is { } state)
        {
            _wanted.Add(id);
            await StartPluginAsync(state.Plugin).ConfigureAwait(true);
            await RememberAsync(id).ConfigureAwait(true);
        }
    }

    /// <summary>Stops a plugin and leaves it off.</summary>
    /// <param name="id">The plugin's id.</param>
    /// <returns>A task that completes once the choice is saved.</returns>
    public async Task TurnOffAsync(string id)
    {
        _wanted.Remove(id);
        if (_running.Remove(id, out var running))
        {
            Stop(id, running);
            SetState(id, isRunning: false, problem: null);
        }

        await RememberAsync(id).ConfigureAwait(true);
    }

    /// <summary>Stops every plugin; they start again with the app.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        foreach (var (id, running) in _running)
        {
            Stop(id, running);
        }

        _running.Clear();
    }

    private async Task StartPluginAsync(InstalledPlugin plugin)
    {
        var id = plugin.Manifest.Id;
        if (plugin.Manifest.ApiVersion != PluginApi.Version)
        {
            LogOtherVersion(id, plugin.Manifest.ApiVersion, PluginApi.Version);
            SetState(id, isRunning: false, OtherVersionProblem);
            return;
        }

        try
        {
            var create = await Task.Run(() => _source.Load(plugin)).ConfigureAwait(true);

            // While its DLL was loading, it was started by another call or turned off, or the app was closed.
            if (_isDisposed || _running.ContainsKey(id) || !_wanted.Contains(id))
            {
                return;
            }

            _running[id] = Run(plugin.Manifest, create);
        }
        catch (Exception ex)
        {
            // A boundary: this is other people's code, and it can fail in any way.
            LogStartFailed(ex, id);
            SetState(id, isRunning: false, $"Could not start: {ex.Message}");
            return;
        }

        LogStarted(id, plugin.Manifest.Version);
        SetState(id, isRunning: true, problem: null);
    }

    private RunningPlugin Run(PluginManifest manifest, Func<IPlugin> create)
    {
        var host = _hosts.Create(manifest);
        IPlugin? plugin = null;
        try
        {
            plugin = create();
            plugin.Start(host);
            return new RunningPlugin(plugin, host);
        }
        catch
        {
            // Whatever it had set up before failing must not stay behind.
            if (plugin is not null)
            {
                DisposeSafely(manifest.Id, plugin);
            }

            DisposeSafely(manifest.Id, host);
            throw;
        }
    }

    private void Stop(string id, RunningPlugin running)
    {
        DisposeSafely(id, running.Plugin);
        DisposeSafely(id, running.Host);
        LogStopped(id);
    }

    private void DisposeSafely(string id, IDisposable part)
    {
        try
        {
            part.Dispose();
        }
        catch (Exception ex)
        {
            // A boundary, as in starting. The host closes windows with the plugin's code in them, so it can fail too.
            LogStopFailed(ex, id);
        }
    }

    private void SetState(string id, bool isRunning, string? problem)
    {
        var index = _plugins.FindIndex(state => state.Plugin.Manifest.Id == id);
        _plugins[index] = _plugins[index] with { IsRunning = isRunning, Problem = problem };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Saves what is true now, so quick changes of mind cannot leave the older choice behind.
    private async Task RememberAsync(string id)
    {
        var isOn = _running.ContainsKey(id);
        try
        {
            await Task.Run(() => _settings.Update(settings => settings with
            {
                EnabledPlugins = settings.EnabledPlugins.Where(other => other != id).Concat(isOn ? [id] : []).ToList(),
            })).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogChoiceNotSaved(id, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Plugin {PluginId} {Version} started")]
    private partial void LogStarted(string pluginId, string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Plugin {PluginId} stopped")]
    private partial void LogStopped(string pluginId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Plugin {PluginId} is for plugin contract {Wanted}, this is {Offered}")]
    private partial void LogOtherVersion(string pluginId, int wanted, int offered);

    [LoggerMessage(Level = LogLevel.Error, Message = "Plugin {PluginId} could not start")]
    private partial void LogStartFailed(Exception exception, string pluginId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Plugin {PluginId} failed while stopping")]
    private partial void LogStopFailed(Exception exception, string pluginId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save whether plugin {PluginId} is on: {Reason}")]
    private partial void LogChoiceNotSaved(string pluginId, string reason);

    private sealed record RunningPlugin(IPlugin Plugin, IOwnedPluginHost Host);
}
