using Microsoft.Extensions.Logging;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Deletes the graphs of songs that were not played for a year. Looks through them once a month at most, and only when
/// the app has been open for a while, so it is not in the way of starting it.
/// </summary>
public sealed partial class SoundGraphExpiry : IDisposable
{
    private const int LifetimeYears = 1;

    private static readonly TimeSpan Interval = TimeSpan.FromDays(30);
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(1);

    private readonly ISoundGraphStore _store;
    private readonly TimeProvider _time;
    private readonly ILogger<SoundGraphExpiry> _logger;
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>Initializes a new instance of the <see cref="SoundGraphExpiry"/> class.</summary>
    /// <param name="store">Keeps the graphs.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The logger.</param>
    public SoundGraphExpiry(ISoundGraphStore store, TimeProvider time, ILogger<SoundGraphExpiry> logger)
    {
        _store = store;
        _time = time;
        _logger = logger;
    }

    /// <summary>Has the graphs looked through in the background in a while, if it is time again. Call it once.</summary>
    /// <returns>A task that completes once that is done, or the app closes. It never fails.</returns>
    public Task StartAsync() => RunAsync(_stopping.Token);

    /// <summary>Deletes what was not played for a year, unless the last time this was done is less than a month ago.</summary>
    /// <param name="cancellationToken">Stops the work; the rest is done the next time.</param>
    public void DeleteExpired(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().UtcDateTime;

        // One in the future comes from a clock that was wrong, and could put this off for years.
        if (_store.FindLastCleanUp() is { } last && last <= now && now - last < Interval)
        {
            return;
        }

        var count = _store.DeleteUnused(now.AddYears(-LifetimeYears), cancellationToken);
        LogDeleted(count);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_stopping.IsCancellationRequested)
        {
            return;
        }

        _stopping.Cancel();
        _stopping.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(StartDelay, _time, cancellationToken).ConfigureAwait(false);
            DeleteExpired(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // The app closes; the next start tries again.
        }
        catch (Exception ex)
        {
            // Owner of this background work: nothing depends on it, so log and go on.
            LogFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} sound graph(s) of songs not played for a year")]
    private partial void LogDeleted(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not look through the sound graphs")]
    private partial void LogFailed(Exception exception);
}
