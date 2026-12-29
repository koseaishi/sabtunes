using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// Sends every song that counts as played to the user's Last.fm profile.
/// </summary>
/// <remarks>
/// Create, start and dispose it on the UI thread, where playback raises its events. Everything else happens in one
/// background loop, so plays are stored and sent in order and playback never waits for the network.
/// </remarks>
public sealed partial class ScrobbleService : IDisposable
{
    // How often plays that could not be sent are tried again. The next song that counts also tries.
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(5);

    // How long plays are collected when the profile is not live, unless they fill a request sooner.
    private static readonly TimeSpan CollectingTime = TimeSpan.FromHours(1);

    private readonly PlaybackService _playback;
    private readonly IPendingScrobbles _pending;
    private readonly ILastFmClient _client;
    private readonly ILastFmAccountStore _accounts;
    private readonly TimeProvider _time;
    private readonly ILogger<ScrobbleService> _logger;
    private readonly Channel<Func<CancellationToken, Task>> _work = Channel.CreateUnbounded<Func<CancellationToken, Task>>(
        new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _stopping = new();
    private ITimer? _retryTimer;

    // Used by the background loop only.
    private LastFmAccount? _account;
    private long _lastSendingAt;

    // Used on the UI thread only.
    private DateTime _startedUtc;
    private Task _storing = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="ScrobbleService"/> class.</summary>
    /// <param name="playback">Reports what plays.</param>
    /// <param name="pending">Keeps plays until they are sent.</param>
    /// <param name="client">Talks to Last.fm.</param>
    /// <param name="accounts">Keeps the connected profile.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The logger.</param>
    public ScrobbleService(
        PlaybackService playback,
        IPendingScrobbles pending,
        ILastFmClient client,
        ILastFmAccountStore accounts,
        TimeProvider time,
        ILogger<ScrobbleService> logger)
    {
        _playback = playback;
        _pending = pending;
        _client = client;
        _accounts = accounts;
        _time = time;
        _logger = logger;
        _startedUtc = time.GetUtcNow().UtcDateTime;
    }

    /// <summary>Raised on a background thread when <see cref="Status"/> changed.</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Gets how scrobbling is going.</summary>
    public ScrobbleStatus Status { get; private set; } = new(Account: null, WaitingCount: 0, Problem: null);

    /// <summary>Starts listening to playback, and sends what was left from the last session.</summary>
    public void Start()
    {
        _playback.TrackFinished += OnTrackFinished;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _ = Task.Run(() => RunAsync(_stopping.Token));
        Post(_ =>
        {
            _account = _accounts.Load();
            UpdateStatus(problem: null);
            return Task.CompletedTask;
        });
        PostSend();
        _retryTimer = _time.CreateTimer(_ => PostSendWhenDue(), state: null, RetryInterval, RetryInterval);
    }

    /// <summary>Sends plays to a profile from now on.</summary>
    /// <param name="account">The connected profile.</param>
    /// <returns>A task that completes once it is saved.</returns>
    public Task ConnectAsync(LastFmAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return ChangeAccountAsync(previous =>
        {
            // Connecting again keeps what is waiting; another profile must not get it.
            return previous?.UserName == account.UserName
                ? (account with { IsLive = previous.IsLive }, IsForAnother: false)
                : (account, IsForAnother: true);
        });
    }

    /// <summary>Forgets the profile, and the plays that were waiting for it.</summary>
    /// <returns>A task that completes once they are gone.</returns>
    public Task DisconnectAsync() => ChangeAccountAsync(_ => (null, IsForAnother: true));

    /// <summary>Pauses or resumes scrobbling. Songs played while paused are never sent.</summary>
    /// <param name="isEnabled">Whether to send plays.</param>
    /// <returns>A task that completes once it is saved.</returns>
    public Task SetEnabledAsync(bool isEnabled) =>
        ChangeAccountAsync(account => (account is null ? null : account with { IsEnabled = isEnabled }, IsForAnother: false));

    /// <summary>Chooses between keeping the profile up to date song by song and sending several plays together.</summary>
    /// <param name="isLive">Whether to show what plays now and send each play at once.</param>
    /// <returns>A task that completes once it is saved.</returns>
    public Task SetLiveAsync(bool isLive) =>
        ChangeAccountAsync(account => (account is null ? null : account with { IsLive = isLive }, IsForAnother: false));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_stopping.IsCancellationRequested)
        {
            return;
        }

        _playback.TrackFinished -= OnTrackFinished;
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _retryTimer?.Dispose();
        _work.Writer.TryComplete();
        _stopping.Cancel();
        _stopping.Dispose();
    }

    /// <summary>Waits until everything posted so far is done. For tests.</summary>
    internal async Task FlushAsync()
    {
        await _storing.ConfigureAwait(false);
        await RunInLoopAsync(_ => Task.CompletedTask).ConfigureAwait(false);
    }

    private void OnCurrentTrackChanged(object? sender, EventArgs e)
    {
        // Also raised for the song put back from the last session, which has not started.
        if (_playback.State == PlayerState.Stopped || _playback.CurrentTrack is not { } track)
        {
            return;
        }

        _startedUtc = _time.GetUtcNow().UtcDateTime;
        if (Scrobble.TryCreate(track, _startedUtc) is { } playing)
        {
            Post(token => ShowPlayingAsync(playing, token));
        }
    }

    // Raised before the next song becomes current, so the start time is still that of the finished one.
    private void OnTrackFinished(object? sender, TrackFinishedEventArgs e)
    {
        if (Status.Account is { IsEnabled: true } && Scrobble.TryCreate(e.Track, _startedUtc) is { } scrobble)
        {
            _storing = StoreAsync(_storing, scrobble);
        }
    }

    // Apart from the loop, which can be waiting for the network: a play is on disk at once, whatever happens next.
    private async Task StoreAsync(Task previous, Scrobble scrobble)
    {
        await previous.ConfigureAwait(false);
        try
        {
            await Task.Run(() => _pending.Add(scrobble)).ConfigureAwait(false);
            PostSendWhenDue();
        }
        catch (Exception ex)
        {
            // Top of the background work for one play: it is lost, but the next ones must not be.
            LogWorkFailed(ex);
        }
    }

    private Task SendWhenDueAsync(CancellationToken cancellationToken)
    {
        var isDue = _account is { IsLive: true }
            || Status.Problem is not null
            || _pending.Count() >= ILastFmClient.BatchSize
            || _time.GetElapsedTime(_lastSendingAt) >= CollectingTime;
        if (isDue)
        {
            return SendWaitingAsync(cancellationToken);
        }

        UpdateStatus(Status.Problem);
        return Task.CompletedTask;
    }

    private async Task SendWaitingAsync(CancellationToken cancellationToken)
    {
        _lastSendingAt = _time.GetTimestamp();
        LastFmException? problem = null;
        if (_account is { IsEnabled: true } account)
        {
            try
            {
                while (_pending.GetOldest(ILastFmClient.BatchSize) is { Count: > 0 } batch)
                {
                    await SendAsync(account, batch, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (LastFmException ex)
            {
                LogNotSent(ex.Message);
                problem = ex;
            }
        }

        UpdateStatus(problem);
    }

    private async Task SendAsync(LastFmAccount account, IReadOnlyList<(long Id, Scrobble Scrobble)> batch, CancellationToken cancellationToken)
    {
        try
        {
            var ignoredCount = await _client.ScrobbleAsync(account, batch.Select(entry => entry.Scrobble).ToList(), cancellationToken)
                .ConfigureAwait(false);
            LogSent(batch.Count, ignoredCount);
        }
        catch (LastFmException ex) when (ex.Problem == LastFmProblem.InvalidPlay && batch.Count > 1)
        {
            // One bad play must not hold back the others for good, so find it.
            foreach (var entry in batch)
            {
                await SendAsync(account, [entry], cancellationToken).ConfigureAwait(false);
            }

            return;
        }
        catch (LastFmException ex) when (ex.Problem == LastFmProblem.InvalidPlay)
        {
            LogPlayDropped(batch[0].Scrobble.Artist, batch[0].Scrobble.Title);
        }

        _pending.Remove(batch.Select(entry => entry.Id).ToList());
    }

    // Best effort: it is out of date by the next song anyway.
    private async Task ShowPlayingAsync(Scrobble playing, CancellationToken cancellationToken)
    {
        if (_account is not { IsEnabled: true, IsLive: true } account)
        {
            return;
        }

        try
        {
            await _client.SetNowPlayingAsync(account, playing, cancellationToken).ConfigureAwait(false);
        }
        catch (LastFmException ex)
        {
            LogNowPlayingNotSent(ex.Message);
        }
    }

    private Task ChangeAccountAsync(Func<LastFmAccount?, (LastFmAccount? Account, bool IsForAnother)> change) => RunInLoopAsync(_ =>
    {
        var (changed, isForAnother) = change(_account);
        _accounts.Save(changed);
        _account = changed;
        if (isForAnother)
        {
            _pending.Clear();
        }

        UpdateStatus(problem: null);
        PostSend();
        return Task.CompletedTask;
    });

    private void UpdateStatus(LastFmException? problem)
    {
        var status = new ScrobbleStatus(_account, _pending.Count(), problem);
        if (status != Status)
        {
            Status = status;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void PostSend() => Post(SendWaitingAsync);

    private void PostSendWhenDue() => Post(SendWhenDueAsync);

    // Refused only once the service is stopping.
    private bool Post(Func<CancellationToken, Task> work) => _work.Writer.TryWrite(work);

    // Unlike posted work, its failure goes to the caller.
    private Task RunInLoopAsync(Func<CancellationToken, Task> work)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var isPosted = Post(async token =>
        {
            try
            {
                await work(token).ConfigureAwait(false);
                done.SetResult();
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        });
        return isPosted ? done.Task : Task.FromException(new ObjectDisposedException(nameof(ScrobbleService)));
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        // Ends when Dispose completes the channel; work still in it finds its token cancelled.
        await foreach (var work in _work.Reader.ReadAllAsync(CancellationToken.None).ConfigureAwait(false))
        {
            try
            {
                await work(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                LogStoppedWhileSending();
            }
            catch (Exception ex)
            {
                // Top of the background loop: one failure must not end scrobbling for the session.
                LogWorkFailed(ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Closing before Last.fm answered; plays not sent stay waiting")]
    private partial void LogStoppedWhileSending();

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent {Count} play(s) to Last.fm, which ignored {IgnoredCount}")]
    private partial void LogSent(int count, int ignoredCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Last.fm does not accept the play of {Title} by {Artist}; it was dropped")]
    private partial void LogPlayDropped(string artist, string title);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Plays could not be sent to Last.fm and stay waiting: {Reason}")]
    private partial void LogNotSent(string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Last.fm was not told what is playing: {Reason}")]
    private partial void LogNowPlayingNotSent(string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Scrobbling failed unexpectedly")]
    private partial void LogWorkFailed(Exception exception);
}
