using Microsoft.Extensions.Logging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Opens the files of tracks for the engine, with the gain that evens out their loudness.
/// </summary>
internal sealed partial class TrackOpener
{
    private readonly IAudioEngine _engine;
    private readonly ILogger _logger;
    private readonly PlaybackOptions _options;

    /// <summary>Initializes a new instance of the <see cref="TrackOpener"/> class.</summary>
    /// <param name="engine">Opens the files.</param>
    /// <param name="options">The gain to start with.</param>
    /// <param name="logger">The logger.</param>
    public TrackOpener(IAudioEngine engine, PlaybackOptions options, ILogger logger)
    {
        _engine = engine;
        _logger = logger;

        // A copy: the mode changes with the user's settings.
        _options = new PlaybackOptions { ReplayGainMode = options.ReplayGainMode, PreampDb = options.PreampDb };
    }

    /// <summary>Changes how loudness is evened out, also for the tracks the engine holds already.</summary>
    /// <param name="mode">The new mode.</param>
    /// <param name="current">The current track, if any.</param>
    /// <param name="next">The queued track, if any.</param>
    public void ChangeMode(ReplayGainMode mode, Track? current, Track? next)
    {
        _options.ReplayGainMode = mode;
        ApplyGain(current, next);
    }

    /// <summary>Gives the tracks the engine holds the gain of the mode that counts now.</summary>
    /// <param name="current">The current track, if any.</param>
    /// <param name="next">The queued track, if any.</param>
    public void ApplyGain(Track? current, Track? next) => _engine.ChangeGain(GetGainDb(current), GetGainDb(next));

    /// <summary>Opens a track's file off the calling thread.</summary>
    /// <param name="track">The track.</param>
    /// <returns>The opened file, or <see langword="null"/> when it cannot be played (the reason is logged).</returns>
    public async Task<IAudioTrack?> OpenAsync(Track track)
    {
        while (true)
        {
            var gainDb = GetGainDb(track);
            var opened = await OpenAsync(track, gainDb).ConfigureAwait(true);
            if (opened is null || gainDb.Equals(GetGainDb(track)))
            {
                return opened;
            }

            // The mode changed meanwhile.
            opened.Dispose();
        }
    }

    private Task<IAudioTrack?> OpenAsync(Track track, double gainDb) =>
        Task.Run(() =>
        {
            if (_engine.TryOpen(track.Path, gainDb, out var opened, out var error))
            {
                return opened;
            }

            LogTrackUnplayable(track.Path, error);
            return null;
        });

    private double GetGainDb(Track? track) => track is null ? 0 : ReplayGain.GetGainDb(track, _options);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cannot play {Path}: {Reason}")]
    private partial void LogTrackUnplayable(string path, string reason);
}
