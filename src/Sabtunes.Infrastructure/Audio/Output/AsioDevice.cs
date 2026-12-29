using ManagedBass;
using ManagedBass.Asio;
using Microsoft.Extensions.Logging;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Two output channels of the ASIO driver that <see cref="AsioDrivers"/> has loaded.
/// </summary>
internal sealed partial class AsioDevice : IPullDevice
{
    private const AsioChannelResetFlags Everything = AsioChannelResetFlags.Enable | AsioChannelResetFlags.Join
        | AsioChannelResetFlags.Pause | AsioChannelResetFlags.Format | AsioChannelResetFlags.Rate | AsioChannelResetFlags.Volume;

    private const int AllChannels = -1;
    private const int DriverDefault = 0;

    // Drivers also report the changes that opening them makes.
    private static readonly TimeSpan SettlingTime = TimeSpan.FromSeconds(1);

    private readonly AsioDrivers _drivers;
    private readonly ILogger _logger;
    private readonly long _openedAt = Environment.TickCount64;

    private AsioDevice(AsioDrivers drivers, string name, int sampleRate, int bitsPerSample, ILogger logger)
    {
        _drivers = drivers;
        _logger = logger;
        Name = name;
        SampleRate = sampleRate;
        BitsPerSample = bitsPerSample;
        _drivers.Changed += OnDriverChanged;
    }

    public event Action? ReopenNeeded;

    public string Name { get; }

    // Windows does not know which of its devices an ASIO driver plays to.
    public string EndpointId => "";

    public int SampleRate { get; }

    public int BitsPerSample { get; }

    public TimeSpan Latency => TimeSpan.FromSeconds((double)Math.Max(BassAsio.GetLatency(false), 0) / SampleRate);

    public static bool Supports(int sampleRate) => BassAsio.CheckRate(sampleRate);

    /// <summary>Sets the loaded driver up to play a mixer.</summary>
    /// <param name="drivers">Has the driver loaded.</param>
    /// <param name="name">The driver's name.</param>
    /// <param name="firstChannel">The first of the two channels.</param>
    /// <param name="mixer">The mixer to fetch from.</param>
    /// <param name="sampleRate">The mixer's rate, which the driver supports.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The device, or <see langword="null"/> on failure; see <see cref="BassAsio.LastError"/>.</returns>
    public static AsioDevice? TryOpen(
        AsioDrivers drivers, string name, int firstChannel, int mixer, int sampleRate, ILogger logger)
    {
        if (!TrySetRate(sampleRate) || !BassAsio.ChannelEnableBass(false, firstChannel, mixer, true))
        {
            return null;
        }

        var bits = BassAsio.ChannelGetInfo(false, firstChannel, out var channel) ? BitsOf(channel.Format) : 0;
        return new AsioDevice(drivers, name, sampleRate, bits, logger);
    }

    public bool Start()
    {
        if (BassAsio.IsStarted || BassAsio.Start(DriverDefault, DriverDefault))
        {
            return true;
        }

        LogNotStarted(Name, BassAsio.LastError);
        return false;
    }

    public void Stop()
    {
        if (BassAsio.IsStarted)
        {
            BassAsio.Stop();
        }
    }

    // Starting a driver takes longer than playing its small buffer.
    public bool Flush() => true;

    // The driver stays loaded for the next song.
    public void Dispose()
    {
        _drivers.Changed -= OnDriverChanged;
        Stop();
        BassAsio.ChannelReset(false, AllChannels, Everything);
    }

    private static bool TrySetRate(int sampleRate)
    {
        try
        {
            BassAsio.Rate = sampleRate;
            return true;
        }
        catch (BassException)
        {
            // ManagedBass throws here instead of returning false; the error stays readable.
            return false;
        }
    }

    private static int BitsOf(AsioSampleFormat format) => format switch
    {
        AsioSampleFormat.Bit16 => 16,
        AsioSampleFormat.Bit24 => 24,
        AsioSampleFormat.Bit32 or AsioSampleFormat.Float => 32,
        _ => 0,
    };

    private void OnDriverChanged()
    {
        if (Environment.TickCount64 - _openedAt > SettlingTime.TotalMilliseconds)
        {
            ReopenNeeded?.Invoke();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "ASIO driver {Driver} did not start: {Error}")]
    private partial void LogNotStarted(string driver, Errors error);
}
