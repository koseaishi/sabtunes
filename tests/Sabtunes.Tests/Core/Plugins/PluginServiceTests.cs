using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Plugins;

public sealed class PluginServiceTests : IDisposable
{
    private readonly FakePlugins _plugins = new();
    private readonly InMemoryUserSettingsStore _settings = new();
    private readonly PluginService _service;

    public PluginServiceTests()
    {
        _plugins.Install("a");
        _plugins.Install("b");
        _service = new PluginService(
            _plugins, _plugins, new UserSettingsService(_settings), NullLogger<PluginService>.Instance);
    }

    public void Dispose()
    {
        _service.Dispose();
        _plugins.Dispose();
    }

    [Fact]
    public async Task TurnOffAsync_WhileAPluginBeforeItLoads_IsNeverStarted()
    {
        _settings.Stored = new UserSettings { EnabledPlugins = ["a", "b"] };
        _plugins.LoadGate.Reset();
        var starting = _service.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _service.Plugins.Count > 0, TimeSpan.FromSeconds(5)));

        await _service.TurnOffAsync("a");
        await _service.TurnOffAsync("b");
        _plugins.LoadGate.Set();
        await starting;

        Assert.Empty(_plugins.Events);
        Assert.Empty(_settings.Stored.EnabledPlugins);
    }

    [Fact]
    public async Task StartAsync_NothingTurnedOn_ListsPluginsWithoutStartingThem()
    {
        await _service.StartAsync();

        Assert.Equal(["a", "b"], _service.Plugins.Select(state => state.Plugin.Manifest.Id));
        Assert.All(_service.Plugins, state => Assert.False(state.IsRunning));
        Assert.Empty(_plugins.Events);
    }

    [Fact]
    public async Task StartAsync_StartsOnlyThePluginsTurnedOn()
    {
        _settings.Stored = new UserSettings { EnabledPlugins = ["b", "gone"] };

        await _service.StartAsync();

        Assert.Equal(["start b"], _plugins.Events);
        Assert.True(State("b").IsRunning);
    }

    [Fact]
    public async Task StartAsync_OneFails_ReportsItAndStartsTheOthers()
    {
        _settings.Stored = new UserSettings { EnabledPlugins = ["a", "b"] };
        _plugins.FailingToStart.Add("a");

        await _service.StartAsync();

        Assert.False(State("a").IsRunning);
        Assert.Contains("no luck", State("a").Problem, StringComparison.Ordinal);
        Assert.True(State("b").IsRunning);
        Assert.Equal(["start a", "stop a", "close host a", "start b"], _plugins.Events);

        // Perhaps only this once: it gets another chance the next time.
        Assert.Contains("a", _settings.Stored.EnabledPlugins);
    }

    [Fact]
    public async Task StartAsync_MadeForAnotherVersion_IsNotStarted()
    {
        _plugins.Install("old", apiVersion: 0);
        _settings.Stored = new UserSettings { EnabledPlugins = ["old"] };

        await _service.StartAsync();

        Assert.Empty(_plugins.Events);
        Assert.NotNull(State("old").Problem);
    }

    [Fact]
    public async Task TurnOnAsync_StartsAndRemembers()
    {
        await _service.StartAsync();

        await _service.TurnOnAsync("a");

        Assert.True(State("a").IsRunning);
        Assert.Equal(["a"], _settings.Stored.EnabledPlugins);
    }

    [Fact]
    public async Task TurnOnAsync_Twice_StartsOnce()
    {
        await _service.StartAsync();

        await RunOneAtATimeAsync(() => Task.WhenAll(_service.TurnOnAsync("a"), _service.TurnOnAsync("a")));

        Assert.Equal(["start a"], _plugins.Events);
        Assert.Equal(["a"], _settings.Stored.EnabledPlugins);
    }

    [Fact]
    public async Task TurnOnAsync_Fails_StaysOffAtTheNextStart()
    {
        _plugins.FailingToStart.Add("a");
        await _service.StartAsync();

        await _service.TurnOnAsync("a");

        Assert.False(State("a").IsRunning);
        Assert.NotNull(State("a").Problem);
        Assert.Empty(_settings.Stored.EnabledPlugins);
    }

    [Fact]
    public async Task TurnOffAsync_StopsAndForgets_EvenWhenThePluginFails()
    {
        _plugins.FailingToStop.Add("a");
        await _service.StartAsync();
        await _service.TurnOnAsync("a");

        await _service.TurnOffAsync("a");

        Assert.Equal(["start a", "stop a", "close host a"], _plugins.Events);
        Assert.False(State("a").IsRunning);
        Assert.Empty(_settings.Stored.EnabledPlugins);
    }

    [Fact]
    public async Task Dispose_StopsPluginsButKeepsThemTurnedOn()
    {
        await _service.StartAsync();
        await _service.TurnOnAsync("a");

        _service.Dispose();

        Assert.Equal(["start a", "stop a", "close host a"], _plugins.Events);
        Assert.Equal(["a"], _settings.Stored.EnabledPlugins);
    }

    // As on the app's UI thread, which the service is made for: calls overlap, but never run at the same moment.
    private static Task RunOneAtATimeAsync(Func<Task> calls) => Task.Factory.StartNew(
        calls, CancellationToken.None, TaskCreationOptions.None, new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler).Unwrap();

    private PluginState State(string id) => _service.Plugins.Single(state => state.Plugin.Manifest.Id == id);
}
