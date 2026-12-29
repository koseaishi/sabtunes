using ManagedBass;
using ManagedBass.Mix;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Plays through the Windows mixer, together with other apps. BASS plays the mixer itself and follows the device that
/// Windows uses, if none was picked.
/// </summary>
internal sealed partial class SharedOutput : IAudioOutput
{
    private const int ChannelCount = 2;

    // Long enough to avoid a click on pause and resume, short enough to feel instant.
    private const int FadeMilliseconds = 40;

    private readonly ILogger _logger;
    private readonly int _device;

    // BASS holds a raw pointer to the callback; keeping it in a field stops the GC from collecting it.
    private readonly SyncProcedure _onFadeFinished;

    private int _isPausing;

    private SharedOutput(OutputChoice choice, WindowsDevice endpoint, int device, ILogger logger)
    {
        Choice = choice;
        DeviceName = endpoint.Name;
        EndpointId = endpoint.Id;
        _logger = logger;
        _device = device;
        _onFadeFinished = OnFadeFinished;
        SampleRate = Bass.GetInfo(out var info) && info.SampleRate > 0 ? info.SampleRate : BassRuntime.DefaultSampleRate;
        Mixer = BassMix.CreateMixerStream(SampleRate, ChannelCount, BassFlags.Float | BassFlags.MixerNonStop);
        if (Mixer != 0 && Bass.ChannelSetSync(Mixer, SyncFlags.Slided, 0, _onFadeFinished, IntPtr.Zero) == 0)
        {
            // Without it a fade-out would never pause the mixer; the track would run on silently.
            LogFailure("set the fade sync", Bass.LastError);
        }
    }

    // Windows and BASS adapt to a changed device by themselves.
    public event Action? ReopenNeeded
    {
        add { }
        remove { }
    }

    public OutputChoice Choice { get; }

    public string DeviceName { get; }

    public string EndpointId { get; }

    public int Mixer { get; }

    public int SampleRate { get; }

    public int BitsPerSample => 0;

    /// <summary>Opens a device.</summary>
    /// <param name="choice">What it is opened for.</param>
    /// <param name="endpoint">The device as Windows knows it.</param>
    /// <param name="device">BASS's number for it, or -1 for the one Windows uses.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="error">Why it failed.</param>
    /// <returns>The output, or <see langword="null"/> on failure.</returns>
    public static SharedOutput? TryOpen(
        OutputChoice choice, WindowsDevice endpoint, int device, ILogger logger, out Errors error)
    {
        // Kept at once: the next successful call into BASS clears it.
        error = Errors.OK;
        try
        {
            if (!Bass.Init(device, BassRuntime.DefaultSampleRate, DeviceInitFlags.Default, IntPtr.Zero, IntPtr.Zero)
                && (error = Bass.LastError) != Errors.Already)
            {
                return null;
            }

            if (device >= 0)
            {
                Bass.CurrentDevice = device;
            }

            var output = new SharedOutput(choice, endpoint, Bass.CurrentDevice, logger);
            if (output.Mixer != 0)
            {
                error = Errors.OK;
                return output;
            }

            error = Bass.LastError;
            output.LogFailure("create the mixer", error);
            output.Dispose();
            return null;
        }
        finally
        {
            // This thread decodes files later, and those must not hang on a device that can go away.
            BassRuntime.UseForDecoding();
        }
    }

    // Windows converts whatever it gets.
    public bool Suits(int sampleRate) => true;

    public void Hold() => Bass.ChannelPause(Mixer);

    public bool Start(double volume)
    {
        Volatile.Write(ref _isPausing, 0);
        SlideVolume(volume, 0);
        return Check(Bass.ChannelPlay(Mixer, Restart: true), "start the output");
    }

    public void Stop() => Bass.ChannelPause(Mixer);

    public void Pause()
    {
        Volatile.Write(ref _isPausing, 1);
        if (!SlideVolume(0, FadeMilliseconds))
        {
            // No fade possible: pause hard rather than keep playing.
            Bass.ChannelPause(Mixer);
        }
    }

    public bool Resume(double volume)
    {
        Volatile.Write(ref _isPausing, 0);
        var isPlaying = Check(Bass.ChannelPlay(Mixer), "resume the output");
        SlideVolume(volume, FadeMilliseconds);
        return isPlaying;
    }

    // A 0 ms slide replaces a fade still in progress; a plain attribute set is not documented to.
    public void SetVolume(double volume) => SlideVolume(volume, 0);

    public bool Flush() => Check(Bass.ChannelSetPosition(Mixer, 0), "flush the output");

    public void Dispose()
    {
        Bass.StreamFree(Mixer);
        if (_device == BassRuntime.NoSoundDevice)
        {
            return;
        }

        Bass.CurrentDevice = _device;
        Bass.Free();
        BassRuntime.UseForDecoding();
    }

    private void OnFadeFinished(int sync, int channel, int data, IntPtr user)
    {
        if (Volatile.Read(ref _isPausing) == 0)
        {
            return;
        }

        Bass.ChannelPause(Mixer);

        // Resume may have run between the check and the pause; undo the pause if so.
        if (Volatile.Read(ref _isPausing) == 0)
        {
            Bass.ChannelPlay(Mixer);
        }
    }

    private bool SlideVolume(double volume, int milliseconds) =>
        Check(Bass.ChannelSlideAttribute(Mixer, ChannelAttribute.Volume, (float)volume, milliseconds), "set the volume");

    private bool Check(bool succeeded, string operation)
    {
        if (!succeeded)
        {
            LogFailure(operation, Bass.LastError);
        }

        return succeeded;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "BASS failed to {Operation}: {Error}")]
    private partial void LogFailure(string operation, Errors error);
}
