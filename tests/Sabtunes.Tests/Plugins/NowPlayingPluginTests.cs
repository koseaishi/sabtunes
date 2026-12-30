using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Plugins;
using Sabtunes.Plugins.NowPlaying;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Plugins;

public sealed class NowPlayingPluginTests : IDisposable
{
    private readonly FakePluginPlayer _player = new() { IsPlaying = true };
    private readonly FakeOverlay _overlay = new();
    private readonly NowPlayingPlugin _plugin;

    public NowPlayingPluginTests()
    {
        _plugin = new NowPlayingPlugin(_overlay);
    }

    public void Dispose()
    {
        _plugin.Dispose();
        _overlay.Dispose();
    }

    [Fact]
    public async Task Start_SendsTheSongAsTunaExpectsIt()
    {
        _player.SetTrack("Title");

        _plugin.Start(new PlayerOnlyHost(_player));
        var json = await _overlay.ReceiveAsync();

        using var message = JsonDocument.Parse(json);
        var data = message.RootElement.GetProperty("data");
        Assert.Equal("playing", data.GetProperty("status").GetString());
        Assert.Equal("Title", data.GetProperty("title").GetString());
        Assert.Equal("Artist", data.GetProperty("artists")[0].GetString());
        Assert.Equal("Album", data.GetProperty("album").GetString());
        Assert.Equal(0, data.GetProperty("progress").GetInt64());
        Assert.Equal(180_000, data.GetProperty("duration").GetInt64());
        Assert.Equal(json.Length, _overlay.ContentLength);
    }

    [Fact]
    public async Task Start_OverlayOpenedLater_IsFound()
    {
        _overlay.IsOpen = false;
        _plugin.Start(new PlayerOnlyHost(_player));
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.False(_plugin.Sending.IsCompleted);

        _overlay.IsOpen = true;

        Assert.Contains("stopped", await _overlay.ReceiveAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dispose_WhileSending_EndsWithoutAnError()
    {
        using var overlay = new FakeOverlay { IsSilent = true };
        var logger = new ErrorRecorder();
        var plugin = new NowPlayingPlugin(overlay);
        plugin.Start(new PlayerOnlyHost(_player, logger));
        await overlay.ReceiveAsync();

        plugin.Dispose();

        await plugin.Sending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(logger.Errors);
    }

    private sealed class ErrorRecorder : ILogger
    {
        public List<string> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                Errors.Add(formatter(state, exception));
            }
        }
    }

    private sealed class PlayerOnlyHost(IPluginPlayer player, ILogger? logger = null) : IPluginHost
    {
        public string DataFolder => throw new NotSupportedException();

        public ILogger Logger => logger ?? NullLogger.Instance;

        public IPluginLibrary Library => throw new NotSupportedException();

        public IPluginPlayer Player => player;

        public void AddMenuEntry(PluginMenu menu, string title, Func<IReadOnlyList<PluginTrack>, Task> run) =>
            throw new NotSupportedException();

        public IPluginWindow OpenWindow(PluginWindowOptions options, object content) => throw new NotSupportedException();
    }
}
