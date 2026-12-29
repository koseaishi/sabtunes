using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Listens in the background to every song of the library, for auto-playlists with a mood or tags: measures its sound and
/// lets the tag model hear it. Each song is heard once; the rest goes on the next time when the app is closed in between.
/// </summary>
public sealed partial class SongSoundService : IDisposable
{
    // Few enough to leave the disk and the processor to the music and the rest of the computer.
    private const int SongsAtOnce = 2;

    // Stored together, so little is lost when the app closes and the database is not written to all the time.
    private const int BatchSize = 40;

    // Not in the way of starting the app.
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(1);

    // How often to look for songs that were added or changed.
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    private readonly IAudioDecoder _decoder;
    private readonly ISongSoundRepository _repository;
    private readonly ITagModel _model;
    private readonly SongTagService _tags;
    private readonly PreferencesService _preferences;
    private readonly ILogger<SongSoundService> _logger;
    private readonly CancellationTokenSource _stopping = new();

    // Guards the fields below.
    private readonly object _gate = new();

    // Tried in vain since the app started. That is not stored: a drive may only be unplugged, so the next start tries again.
    // Only the round that runs uses it.
    private readonly HashSet<SongFile> _failed = [];

    // Completed to start a round before its time.
    private TaskCompletionSource _wake = CreateWake();

    private CancellationTokenSource? _round;
    private bool _isPaused;
    private bool _findsMoods;
    private bool _forgetsFailed;
    private bool _hasStarted;
    private ListeningProgress? _progress;

    /// <summary>Initializes a new instance of the <see cref="SongSoundService"/> class.</summary>
    /// <param name="decoder">Reads the files.</param>
    /// <param name="repository">Keeps the results.</param>
    /// <param name="model">Tells which tags fit.</param>
    /// <param name="tags">Learns of new results.</param>
    /// <param name="preferences">Tell whether to listen without being asked.</param>
    /// <param name="logger">The logger.</param>
    public SongSoundService(
        IAudioDecoder decoder,
        ISongSoundRepository repository,
        ITagModel model,
        SongTagService tags,
        PreferencesService preferences,
        ILogger<SongSoundService> logger)
    {
        _decoder = decoder;
        _repository = repository;
        _model = model;
        _tags = tags;
        _preferences = preferences;
        _logger = logger;
        _findsMoods = preferences.Current.FindsMoods;
        _isPaused = !_findsMoods;
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Raised on a background thread when <see cref="Progress"/> changed.</summary>
    public event EventHandler? ProgressChanged;

    /// <summary>Gets how far it is, or <see langword="null"/> while it is not listening.</summary>
    public ListeningProgress? Progress
    {
        get
        {
            lock (_gate)
            {
                return _progress;
            }
        }
    }

    /// <summary>Goes on measuring until the app closes. Call it once.</summary>
    /// <returns>A task that completes when the app closes. It never fails.</returns>
    public Task StartAsync()
    {
        // Read here: the app may close before the work begins.
        var stopping = _stopping.Token;
        return Task.Run(() => RunAsync(stopping));
    }

    /// <summary>
    /// Listens to what is missing now, also after a pause, and tries the files again that could not be read. Unless
    /// <see cref="Preferences.FindsMoods"/> is on, it is paused again afterwards.
    /// </summary>
    public void ListenNow()
    {
        if (_stopping.IsCancellationRequested)
        {
            return;
        }

        lock (_gate)
        {
            _isPaused = false;
            _forgetsFailed = true;
            _wake.TrySetResult();
        }
    }

    /// <summary>
    /// Listens to songs that were just added now rather than in a while, unless it is paused or the app is still starting.
    /// </summary>
    public void LookForNewSongs()
    {
        lock (_gate)
        {
            if (_hasStarted && !_isPaused)
            {
                _wake.TrySetResult();
            }
        }
    }

    /// <summary>Stops listening until <see cref="ListenNow"/> or the next start of the app.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            _isPaused = true;
            _round?.Cancel();
        }
    }

    /// <summary>Counts the songs not heard yet. Blocks; call it off the UI thread.</summary>
    /// <returns>How many.</returns>
    public int CountMissing() => GetMissing().Count;

    /// <summary>Measures every song that was not measured yet.</summary>
    /// <param name="cancellationToken">Stops the work; what is stored by then stays.</param>
    public void MeasureMissing(CancellationToken cancellationToken)
    {
        var hasModel = _model.Tags.Count > 0;
        var files = GetMissing().Where(file => !_failed.Contains(file)).ToArray();
        if (files.Length == 0)
        {
            return;
        }

        var startedAt = Stopwatch.GetTimestamp();
        LogStarted(files.Length);
        SetProgress(new ListeningProgress(0, files.Length));

        // Songs are compared with those measured so far, so the first ones should be from all over the library.
        Random.Shared.Shuffle(files);
        var options = new ParallelOptions { MaxDegreeOfParallelism = SongsAtOnce, CancellationToken = cancellationToken };
        var measuredCount = 0;
        foreach (var batch in files.Chunk(BatchSize))
        {
            var songs = new MeasuredSong?[batch.Length];
            Parallel.For(0, batch.Length, options, index =>
            {
                songs[index] = TryMeasure(batch[index], cancellationToken);
                CountHeard();
            });
            var measured = songs.OfType<MeasuredSong>().ToList();
            _repository.Save(measured);
            _tags.Refresh();
            measuredCount += measured.Count;
            _failed.UnionWith(batch.Where((_, index) => songs[index] is null || (hasModel && songs[index]?.TagScores is null)));
        }

        LogFinished(measuredCount, Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_stopping.IsCancellationRequested)
        {
            return;
        }

        _preferences.Changed -= OnPreferencesChanged;
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        var findsMoods = _preferences.Current.FindsMoods;
        lock (_gate)
        {
            if (findsMoods == _findsMoods)
            {
                return;
            }

            _findsMoods = findsMoods;
        }

        if (findsMoods)
        {
            ListenNow();
        }
        else
        {
            Pause();
        }
    }

    private IReadOnlyList<SongFile> GetMissing() =>
        _model.Tags.Count > 0 ? _repository.GetUntagged() : _repository.GetUnmeasured();

    // Two songs can be done at once, and the count must never go back.
    private void CountHeard()
    {
        lock (_gate)
        {
            _progress = _progress is { } progress ? progress with { HeardCount = progress.HeardCount + 1 } : null;
        }

        ProgressChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetProgress(ListeningProgress? progress)
    {
        lock (_gate)
        {
            _progress = progress;
        }

        ProgressChanged?.Invoke(this, EventArgs.Empty);
    }

    private MeasuredSong? TryMeasure(SongFile file, CancellationToken cancellationToken)
    {
        try
        {
            // The decoder logs why a file cannot be read.
            using var audio = _decoder.TryOpen(file.Path);
            if (audio is null || SongPieces.TryRead(audio, cancellationToken) is not { } pieces)
            {
                return null;
            }

            var sound = SongSoundMeter.Measure(pieces);
            cancellationToken.ThrowIfCancellationRequested();
            return new MeasuredSong(file, sound, _model.Tags.Count > 0 ? TryScoreTags(file, pieces, sound) : null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // One file of many: the others must still be measured.
            LogFileFailed(file.Path, ex);
            return null;
        }
    }

    // Without scores the sound is still good for something.
    private float[]? TryScoreTags(SongFile file, SongPieces pieces, SongSound? sound)
    {
        try
        {
            var input = new TagModelInput();
            var patches = sound is null
                ? []
                : pieces.Samples.SelectMany(piece => input.CreatePatches(piece, pieces.SampleRate)).ToArray();
            return patches.Length > 0 ? _model.Score(patches) : [];
        }
        catch (Exception ex)
        {
            // The model runs native code that fails in its own ways. One file of many: the others must still be heard.
            LogNotScored(file.Path, ex);
            return null;
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await WaitForWakeAsync(StartDelay, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                _hasStarted = true;
            }

            while (true)
            {
                RunRound(cancellationToken);
                await WaitForWakeAsync(Interval, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The app closes; the next start goes on.
        }
    }

    // Waits for the time to pass or for ListenNow.
    private async Task WaitForWakeAsync(TimeSpan time, CancellationToken cancellationToken)
    {
        Task wake;
        lock (_gate)
        {
            wake = _wake.Task;
        }

        await Task.WhenAny(wake, Task.Delay(time, cancellationToken)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _wake = _wake.Task.IsCompleted ? CreateWake() : _wake;
        }
    }

    private static TaskCompletionSource CreateWake() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private void RunRound(CancellationToken cancellationToken)
    {
        using var round = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (!TryBeginRound(round))
        {
            return;
        }

        try
        {
            MeasureMissing(round.Token);
            PauseUnlessWanted();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogPaused();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Owner of this background work. The database may only have been busy, so the next round tries again.
            LogFailed(ex);
        }
        finally
        {
            EndRound();
        }
    }

    private bool TryBeginRound(CancellationTokenSource round)
    {
        lock (_gate)
        {
            if (_isPaused)
            {
                return false;
            }

            _round = round;
            if (_forgetsFailed)
            {
                _failed.Clear();
                _forgetsFailed = false;
            }

            return true;
        }
    }

    // The user asked for this round only. When they asked again in the meantime, another one follows first.
    private void PauseUnlessWanted()
    {
        lock (_gate)
        {
            _isPaused = _isPaused || (!_findsMoods && !_wake.Task.IsCompleted);
        }
    }

    private void EndRound()
    {
        lock (_gate)
        {
            _round = null;
        }

        SetProgress(null);
        _model.Unload();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Paused measuring the sound of songs")]
    private partial void LogPaused();

    [LoggerMessage(Level = LogLevel.Information, Message = "Measuring the sound of {Count} song(s) for moods")]
    private partial void LogStarted(int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Measured the sound of {Count} song(s) in {Seconds:F0} s")]
    private partial void LogFinished(int count, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not go on measuring the sound of songs")]
    private partial void LogFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The tag model could not hear {Path}")]
    private partial void LogNotScored(string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not measure the sound of {Path}")]
    private partial void LogFileFailed(string path, Exception exception);
}
