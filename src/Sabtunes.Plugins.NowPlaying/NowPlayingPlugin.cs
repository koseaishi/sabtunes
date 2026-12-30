using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.NowPlaying;

/// <summary>
/// Tells a stream overlay what is playing, for as long as the plugin is on.
/// </summary>
public sealed partial class NowPlayingPlugin : IPlugin
{
    // Often enough that pausing, seeking and the next song show at once, so no events are needed.
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    // Short enough that one lost message does not look to the overlay as if Sabtunes had closed (Saber waits 5 seconds).
    private static readonly TimeSpan IntervalWithoutOverlay = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource _stopping = new();
    private readonly OverlayConnection _overlay;

    public NowPlayingPlugin()
        : this(new SocketsHttpHandler { UseProxy = false })
    {
    }

    internal NowPlayingPlugin(HttpMessageHandler handler)
    {
        _overlay = new OverlayConnection(handler);
    }

    /// <summary>Gets the sending, which ends without an error when the plugin is disposed.</summary>
    internal Task Sending { get; private set; } = Task.CompletedTask;

    public void Start(IPluginHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        Sending = SendRegularlyAsync(host.Player, host.Logger, _stopping.Token);
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
        _overlay.Dispose();
    }

    // Stays on the UI thread between the waits, where the player must be asked.
    private async Task SendRegularlyAsync(IPluginPlayer player, ILogger logger, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(Interval);
        var isConnected = false;
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                // The plugin may have been turned off between the tick and now.
                cancellationToken.ThrowIfCancellationRequested();
                var isReceived = await _overlay.TrySendAsync(TunaTrack.From(player), cancellationToken);
                if (isReceived != isConnected)
                {
                    isConnected = isReceived;
                    LogConnectionChanged(logger, isConnected);
                }

                timer.Period = isConnected ? Interval : IntervalWithoutOverlay;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Turned off.
        }
        catch (Exception ex)
        {
            // The top of background work: nobody else would see it.
            LogSendingFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The stream overlay is receiving songs: {IsConnected}")]
    private static partial void LogConnectionChanged(ILogger logger, bool isConnected);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending songs to the stream overlay stopped")]
    private static partial void LogSendingFailed(ILogger logger, Exception exception);
}
