using ManagedBass;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// An opened BASS decoding stream waiting to be handed to <see cref="BassAudioEngine"/>.
/// </summary>
internal sealed class BassAudioTrack : IAudioTrack
{
    private int _handle;

    public BassAudioTrack(int handle, TimeSpan duration, ChannelInfo info)
    {
        _handle = handle;
        Duration = duration;
        SampleRate = info.Frequency;
        Channels = info.Channels;

        // The upper half tells whether the samples are floating point.
        BitsPerSample = info.OriginalResolution & ushort.MaxValue;
    }

    public TimeSpan Duration { get; }

    public int SampleRate { get; }

    public int Channels { get; }

    /// <summary>Gets the bits per sample in the file, or 0 for a lossy format.</summary>
    public int BitsPerSample { get; }

    /// <summary>Gets or sets the gain that is applied, in dB.</summary>
    public double GainDb { get; set; }

    /// <summary>Transfers the stream to the engine; the track no longer frees it.</summary>
    public int TakeHandle()
    {
        var handle = Interlocked.Exchange(ref _handle, 0);
        return handle != 0
            ? handle
            : throw new InvalidOperationException("The track was already played or disposed.");
    }

    public void Dispose()
    {
        var handle = Interlocked.Exchange(ref _handle, 0);
        if (handle != 0)
        {
            Bass.StreamFree(handle);
        }
    }
}
