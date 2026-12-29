using ManagedBass;
using ManagedBass.Mix;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// An output whose device fetches the mixed samples itself: exclusive WASAPI and ASIO. No code of ours runs on the
/// audio thread, and at full volume the samples reach the device as they were decoded.
/// </summary>
internal sealed partial class PulledOutput : IAudioOutput
{
    private const int ChannelCount = 2;

    // BASS_ATTRIB_MIXER_LATENCY, whose value in ManagedBass is out of date.
    private const ChannelAttribute MixerLatency = (ChannelAttribute)0x15000;

    private const BassFlags MixerFlags = BassFlags.Decode | BassFlags.Float | BassFlags.MixerNonStop | BassFlags.MixerPositionEx;

    // Long enough to avoid a click on pause and resume, short enough to feel instant.
    private static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(40);

    private readonly object _gate = new();
    private readonly IPullDevice _device;
    private readonly Func<int, int?> _chooseRate;
    private readonly ILogger _logger;
    private readonly Timer _stopTimer;
    private readonly int _volumeEffect;

    private bool _isPausing;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="PulledOutput"/> class.</summary>
    /// <param name="choice">What it is opened for.</param>
    /// <param name="device">The device, which this output closes.</param>
    /// <param name="mixer">The mixer the device fetches from, made by <see cref="CreateMixer"/>; freed with this output.</param>
    /// <param name="chooseRate">Picks the device's rate for the rate of a track.</param>
    /// <param name="logger">The logger.</param>
    public PulledOutput(OutputChoice choice, IPullDevice device, int mixer, Func<int, int?> chooseRate, ILogger logger)
    {
        Choice = choice;
        Mixer = mixer;
        _device = device;
        _chooseRate = chooseRate;
        _logger = logger;
        _stopTimer = new Timer(_ => StopWhenPaused());
        _volumeEffect = Bass.ChannelSetFX(mixer, EffectType.Volume, 0);
        if (_volumeEffect == 0)
        {
            LogFailure("add the volume", Bass.LastError);
        }
    }

    public event Action? ReopenNeeded
    {
        add => _device.ReopenNeeded += value;
        remove => _device.ReopenNeeded -= value;
    }

    public OutputChoice Choice { get; }

    public string DeviceName => _device.Name;

    public string EndpointId => _device.EndpointId;

    public int Mixer { get; }

    public int SampleRate => _device.SampleRate;

    public int BitsPerSample => _device.BitsPerSample;

    /// <summary>Makes a mixer that a device can fetch from.</summary>
    /// <param name="sampleRate">The device's rate.</param>
    /// <returns>The mixer, or 0 on failure.</returns>
    public static int CreateMixer(int sampleRate)
    {
        BassRuntime.UseForDecoding();
        return BassMix.CreateMixerStream(sampleRate, ChannelCount, MixerFlags);
    }

    public bool Suits(int sampleRate) => sampleRate == SampleRate || _chooseRate(sampleRate) == SampleRate;

    // The mixer is silent between two tracks, and a device that keeps running starts the next one sooner.
    public void Hold()
    {
    }

    public bool Start(double volume)
    {
        lock (_gate)
        {
            _isPausing = false;

            // Without a working volume it would play at full volume.
            return SlideVolume(volume, TimeSpan.Zero) && StartDevice() && _device.Flush();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _isPausing = false;

            // The next output may have the device by now.
            if (!_isDisposed)
            {
                _device.Stop();
            }
        }
    }

    // The device plays on until the faded samples have passed its buffer.
    public void Pause()
    {
        lock (_gate)
        {
            _isPausing = true;
            SlideVolume(0, FadeTime);
            _stopTimer.Change(FadeTime + _device.Latency, Timeout.InfiniteTimeSpan);
        }
    }

    public bool Resume(double volume)
    {
        lock (_gate)
        {
            _isPausing = false;
            return SlideVolume(volume, FadeTime) && StartDevice();
        }
    }

    public void SetVolume(double volume)
    {
        lock (_gate)
        {
            SlideVolume(volume, FadeTime);
        }
    }

    public bool Flush()
    {
        lock (_gate)
        {
            // Stopped already when paused, and about to be stopped while fading out.
            return _isPausing || _isDisposed || _device.Flush();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _stopTimer.Dispose();
            _device.Dispose();
            Bass.StreamFree(Mixer);
        }
    }

    private void StopWhenPaused()
    {
        lock (_gate)
        {
            if (_isPausing && !_isDisposed)
            {
                _device.Stop();
            }
        }
    }

    private bool StartDevice()
    {
        if (_isDisposed || !_device.Start())
        {
            return false;
        }

        // Has positions, levels and end syncs follow what is heard instead of what was fetched.
        if (!Bass.ChannelSetAttribute(Mixer, MixerLatency, _device.Latency.TotalSeconds))
        {
            LogFailure("set the latency", Bass.LastError);
        }

        return true;
    }

    private bool SlideVolume(double volume, TimeSpan time)
    {
        if (Bass.FXSetParameters(_volumeEffect, new VolumeRamp(volume, time)))
        {
            return true;
        }

        LogFailure("set the volume", Bass.LastError);
        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "BASS failed to {Operation}: {Error}")]
    private partial void LogFailure(string operation, Errors error);
}
