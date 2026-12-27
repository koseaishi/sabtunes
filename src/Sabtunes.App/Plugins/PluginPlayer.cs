using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Plugins;

namespace Sabtunes.App.Plugins;

/// <summary>
/// The player for one plugin, until it is turned off.
/// </summary>
internal sealed class PluginPlayer : IPluginPlayer, IDisposable
{
    private readonly PlaybackService _playback;
    private readonly ILogger _logger;

    public PluginPlayer(PlaybackService playback, ILogger logger)
    {
        _playback = playback;
        _logger = logger;
        _playback.CurrentTrackChanged += OnTrackChanged;
        _playback.TrackDetailsChanged += OnTrackChanged;
        _playback.StateChanged += OnStateChanged;
    }

    public event EventHandler? TrackChanged;

    public event EventHandler? StateChanged;

    public PluginTrack? CurrentTrack => _playback.CurrentTrack is { } track ? PluginTracks.From(track) : null;

    public bool IsPlaying => _playback.State == PlayerState.Playing;

    public TimeSpan Position => _playback.Position;

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnTrackChanged;
        _playback.TrackDetailsChanged -= OnTrackChanged;
        _playback.StateChanged -= OnStateChanged;
    }

    private void OnTrackChanged(object? sender, EventArgs e) => PluginEvents.Raise(TrackChanged, this, _logger);

    private void OnStateChanged(object? sender, EventArgs e) => PluginEvents.Raise(StateChanged, this, _logger);
}
