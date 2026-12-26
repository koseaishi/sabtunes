using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Counts plays: every track playback reports as finished is stored with the time.
/// </summary>
public sealed partial class PlayStatsRecorder : IDisposable
{
    private readonly PlaybackService _playback;
    private readonly IPlayStatsRepository _stats;
    private readonly TimeProvider _time;
    private readonly ILogger<PlayStatsRecorder> _logger;

    /// <summary>Initializes a new instance of the <see cref="PlayStatsRecorder"/> class and starts counting.</summary>
    /// <param name="playback">Reports finished tracks.</param>
    /// <param name="stats">Stores play counts.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The logger.</param>
    public PlayStatsRecorder(PlaybackService playback, IPlayStatsRepository stats, TimeProvider time, ILogger<PlayStatsRecorder> logger)
    {
        _playback = playback;
        _stats = stats;
        _time = time;
        _logger = logger;
        _playback.TrackFinished += OnTrackFinished;
    }

    /// <summary>Raised on the thread playback runs on, once a play is stored.</summary>
    public event EventHandler? PlayRecorded;

    /// <inheritdoc/>
    public void Dispose() => _playback.TrackFinished -= OnTrackFinished;

    // async void: event handler. A count that cannot be stored is logged; playback carries on.
    private async void OnTrackFinished(object? sender, TrackFinishedEventArgs e)
    {
        var path = e.Track.Path;
        var playedUtc = _time.GetUtcNow().UtcDateTime;
        try
        {
            await Task.Run(() => _stats.RecordPlay(path, playedUtc)).ConfigureAwait(true);
            PlayRecorded?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            LogPlayNotRecorded(path, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not count a play of {Path}")]
    private partial void LogPlayNotRecorded(string path, Exception exception);
}
