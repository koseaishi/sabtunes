using System.Threading.Channels;
using ManagedBass;
using ManagedBass.Wasapi;
using Microsoft.Extensions.Logging;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Passes on what BASSWASAPI hears from Windows about devices. The callback only writes down what happened: calling
/// into BASS from it could wait for the very change it reports.
/// </summary>
internal sealed partial class DeviceWatcher : IDeviceWatcher, IDisposable
{
    private readonly Channel<(WasapiNotificationType Type, int Device)> _news =
        Channel.CreateUnbounded<(WasapiNotificationType Type, int Device)>(new UnboundedChannelOptions { SingleReader = true });

    private readonly ILogger<DeviceWatcher> _logger;

    // BASSWASAPI holds a raw pointer to the callback; keeping it in a field stops the GC from collecting it.
    private readonly WasapiNotifyProcedure _onNotify;
    private readonly Task _reading;

    public DeviceWatcher(ILogger<DeviceWatcher> logger)
    {
        _logger = logger;
        _onNotify = (type, device, _) => _news.Writer.TryWrite((type, device));
        _reading = Task.Run(ReadAsync);
        if (!BassWasapi.SetNotify(_onNotify, IntPtr.Zero))
        {
            LogNotWatching(Bass.LastError);
        }
    }

    public event Action<DeviceNotice>? Noticed;

    public void Dispose()
    {
        BassWasapi.SetNotify(null, IntPtr.Zero);
        _news.Writer.TryComplete();
    }

    private static DeviceNoticeKind? KindOf(WasapiNotificationType type) => type switch
    {
        WasapiNotificationType.Enabled => DeviceNoticeKind.Connected,
        WasapiNotificationType.Disabled or WasapiNotificationType.Fail => DeviceNoticeKind.Gone,
        WasapiNotificationType.DefaultOutput => DeviceNoticeKind.BecameDefault,
        _ => null,
    };

    private async Task ReadAsync()
    {
        await foreach (var (type, device) in _news.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                if (KindOf(type) is { } kind && BassWasapi.GetDeviceInfo(device, out var info) && !info.IsInput)
                {
                    LogNoticed(info.Name, type);
                    Noticed?.Invoke(new DeviceNotice(kind, info.ID, info.Name));
                }
            }
            catch (Exception ex)
            {
                // The top of this background work: the next news still counts.
                LogNoticeFailed(ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Audio device {Device}: {Type}")]
    private partial void LogNoticed(string device, WasapiNotificationType type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio devices are not watched: BASS error {Error}")]
    private partial void LogNotWatching(Errors error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not react to a change of an audio device")]
    private partial void LogNoticeFailed(Exception exception);
}
