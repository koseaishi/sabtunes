using ManagedBass;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// An opened BASS decoding stream waiting to be handed to <see cref="BassAudioEngine"/>.
/// </summary>
internal sealed class BassAudioTrack : IAudioTrack
{
    private int _handle;

    public BassAudioTrack(int handle, TimeSpan duration)
    {
        _handle = handle;
        Duration = duration;
    }

    public TimeSpan Duration { get; }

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
