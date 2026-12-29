using ManagedBass;
using ManagedBass.Wasapi;
using Microsoft.Extensions.Logging;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// A device opened in exclusive mode through BASSWASAPI. There is only ever one, so BASSWASAPI finds it by itself.
/// </summary>
internal sealed partial class WasapiDevice : IPullDevice
{
    private const int ChannelCount = 2;

    // BASSWASAPI hands over floating-point samples whatever the device takes, and counts its buffer in those.
    private const int BytesPerFrame = ChannelCount * sizeof(float);

    // Room for a busy moment of the computer, and still a short wait after a press on pause.
    private const float BufferSeconds = 0.1f;

    // WASAPIPROC_BASS: fetch from the BASS channel given as the user data.
    private static readonly IntPtr FetchFromChannel = new(-1);

    private readonly ILogger _logger;

    private WasapiDevice(WindowsDevice device, WasapiInfo info, ILogger logger)
    {
        _logger = logger;
        Name = device.Name;
        EndpointId = device.Id;
        SampleRate = info.Frequency;
        BitsPerSample = info.Format switch
        {
            WasapiFormat.Bit8 => 8,
            WasapiFormat.Bit16 => 16,
            WasapiFormat.Bit24 => 24,
            _ => 32,
        };
        Latency = TimeSpan.FromSeconds((double)info.BufferLength / BytesPerFrame / info.Frequency);
    }

    // A device that fails is reported by DeviceWatcher.
    public event Action? ReopenNeeded
    {
        add { }
        remove { }
    }

    public string Name { get; }

    public string EndpointId { get; }

    public int SampleRate { get; }

    public int BitsPerSample { get; }

    public TimeSpan Latency { get; }

    public static bool Supports(WindowsDevice device, int sampleRate) =>
        BassWasapi.CheckFormat(device.Index, sampleRate, ChannelCount, WasapiInitFlags.Exclusive) != WasapiFormat.Unknown;

    /// <summary>Opens a device at the sample rate of a mixer.</summary>
    /// <param name="device">The device.</param>
    /// <param name="mixer">The mixer to fetch from.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The device, or <see langword="null"/> on failure; see <see cref="Bass.LastError"/>.</returns>
    public static WasapiDevice? TryOpen(WindowsDevice device, int mixer, ILogger logger) =>
        BassWasapi.InitEx(device.Index, 0, 0, WasapiInitFlags.Exclusive, BufferSeconds, 0, FetchFromChannel, new IntPtr(mixer))
        && BassWasapi.GetInfo(out var info)
            ? new WasapiDevice(device, info, logger)
            : null;

    public bool Start()
    {
        if (BassWasapi.IsStarted || BassWasapi.Start())
        {
            return true;
        }

        LogNotStarted(Name, Bass.LastError);
        return false;
    }

    public void Stop() => BassWasapi.Stop(Reset: true);

    public bool Flush()
    {
        Stop();
        return Start();
    }

    public void Dispose() => BassWasapi.Free();

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Device} did not start: {Error}")]
    private partial void LogNotStarted(string device, Errors error);
}
