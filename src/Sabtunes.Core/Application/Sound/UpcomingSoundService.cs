using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Measures the next song in the queue while another plays, so its graph is there as soon as it starts.
/// </summary>
/// <remarks>Create on the UI thread, which <see cref="PlaybackService"/> belongs to.</remarks>
public sealed partial class UpcomingSoundService : IDisposable
{
    // Leaves the start of a song alone, and spares the songs that are only skipped past.
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    private readonly PlaybackService _playback;
    private readonly SoundAnalysisService _analysis;
    private readonly ILogger<UpcomingSoundService> _logger;

    // Cancelled when another song is next.
    private CancellationTokenSource _change = new();

    // The song that is or was measured ahead.
    private string? _next;

    /// <summary>Initializes a new instance of the <see cref="UpcomingSoundService"/> class and starts watching the queue.</summary>
    /// <param name="playback">Knows what plays next.</param>
    /// <param name="analysis">Measures the songs.</param>
    /// <param name="logger">The logger.</param>
    public UpcomingSoundService(PlaybackService playback, SoundAnalysisService analysis, ILogger<UpcomingSoundService> logger)
    {
        _playback = playback;
        _analysis = analysis;
        _logger = logger;
        _playback.CurrentTrackChanged += OnQueueMoved;
        _playback.QueueChanged += OnQueueMoved;
        _playback.RepeatChanged += OnQueueMoved;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnQueueMoved;
        _playback.QueueChanged -= OnQueueMoved;
        _playback.RepeatChanged -= OnQueueMoved;
        _change.Cancel();
        _change.Dispose();
    }

    // async void: event handler. This is only a head start: without it the song is measured when it plays.
    private async void OnQueueMoved(object? sender, EventArgs e)
    {
        // Songs added further down leave the next one as it is.
        var next = _playback.NextTrack?.Path;
        if (next == _next)
        {
            return;
        }

        _next = next;
        try
        {
            _change.Cancel();
            _change.Dispose();
            _change = new CancellationTokenSource();
            // The song playing is measured anyway.
            if (next is null || next == _playback.CurrentTrack?.Path)
            {
                return;
            }

            var cancellationToken = _change.Token;
            await Task.Delay(Delay, cancellationToken).ConfigureAwait(false);
            await _analysis.PrepareAsync(next, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Another song is next, and gets a call of its own.
        }
        catch (Exception ex)
        {
            LogPreparingFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not measure the sound of the next song")]
    private partial void LogPreparingFailed(Exception exception);
}
