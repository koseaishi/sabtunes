using ManagedBass;
using ManagedBass.Mix;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// The playing track and the one after it, joined without a gap: both are decoding streams in a BASSmix mixer in
/// queue mode, which goes on with the next one at the exact sample where the first ends.
/// </summary>
/// <remarks>
/// <para>
/// The queue is itself a source of the output's mixer. It cannot be played directly, as a queue only joins exactly
/// while it may run dry, and an output must not.
/// </para>
/// <para>
/// Used from the UI thread. BASS takes data on its own threads meanwhile, so whatever depends on which of the two
/// tracks is being mixed holds the queue's lock. The "heard" end sync, which BASSmix delays until the end is audible,
/// reports on BASS's sync thread; <see cref="Finish"/> then makes the next track the current one.
/// </para>
/// </remarks>
internal sealed partial class SourceQueue : IDisposable
{
    private const int ChannelCount = 2;

    // BASS_MIXER_QUEUE, which ManagedBass does not name.
    private const BassFlags PlayOneByOne = (BassFlags)0x8000;

    private const BassFlags QueueFlags = BassFlags.Decode | BassFlags.Float | BassFlags.MixerPositionEx | PlayOneByOne;

    // NoRampin keeps track joins sample-exact. The buffer is what levels are read from.
    private const BassFlags SourceFlags = BassFlags.MixerChanNoRampin | BassFlags.MixerChanDownMix | BassFlags.MixerChanBuffer;

    // How much audio a level reading looks at: a little over one 60 Hz frame, so no beat falls between two readings.
    private const float LevelSeconds = 0.02f;

    private readonly ILogger _logger;

    // BASS holds a raw pointer to the callback; keeping it in a field stops the GC from collecting it.
    private readonly SyncProcedure _onEndHeard;

    // Reused, as levels are read on every frame.
    private readonly float[] _levels = new float[ChannelCount];

    // Guards what tests without a UI thread touch from BASS's sync thread.
    private readonly object _gate = new();

    private int _queue;
    private int _current;
    private int _next;
    private BassAudioTrack? _nextTrack;

    public SourceQueue(ILogger logger)
    {
        _logger = logger;
        _onEndHeard = (_, channel, _, _) => EndHeard?.Invoke(channel);
    }

    /// <summary>Raised on BASS's sync thread once the end of a source is heard. Pass it to <see cref="Finish"/>.</summary>
    public event Action<int>? EndHeard;

    public BassAudioTrack? CurrentTrack { get; private set; }

    public TimeSpan Position
    {
        get
        {
            var current = _current;
            var bytes = current == 0 ? 0 : BassMix.ChannelGetPosition(current, PositionFlags.Bytes);
            return bytes <= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(Bass.ChannelBytes2Seconds(current, bytes));
        }
    }

    /// <summary>Gets whether all of the current track was mixed; its end may not have been heard yet.</summary>
    public bool HasCurrentRunOut => _current != 0 && HasRunOut(_current);

    /// <summary>Plugs the queue into the mixer of an output.</summary>
    /// <param name="mixer">The output's mixer.</param>
    /// <param name="sampleRate">The rate of that mixer.</param>
    /// <returns><see langword="false"/> on failure, which is logged.</returns>
    public bool Connect(int mixer, int sampleRate)
    {
        lock (_gate)
        {
            if (_queue != 0 && BassMix.ChannelGetMixer(_queue) == mixer)
            {
                return true;
            }

            FreeQueue();
            BassRuntime.UseForDecoding();
            _queue = BassMix.CreateMixerStream(sampleRate, ChannelCount, QueueFlags);
            if (_queue != 0 && BassMix.MixerAddChannel(mixer, _queue, BassFlags.MixerChanNoRampin))
            {
                return true;
            }

            LogFailure("create the queue", Bass.LastError);
            FreeQueue();
            return false;
        }
    }

    /// <summary>Releases the tracks and unplugs the queue, before its output is closed.</summary>
    public void Disconnect()
    {
        lock (_gate)
        {
            ReleaseTracks();
            FreeQueue();
        }
    }

    /// <summary>Replaces both tracks by one.</summary>
    /// <param name="track">The track, which is released on failure.</param>
    /// <param name="startAt">Where to start in it.</param>
    /// <returns><see langword="false"/> on failure, which is logged.</returns>
    public bool Start(BassAudioTrack track, TimeSpan startAt)
    {
        var handle = track.TakeHandle();
        lock (_gate)
        {
            ReleaseTracks();

            // Positioned before it joins the queue, so nothing from the start of the track is heard.
            if (startAt > TimeSpan.Zero)
            {
                MoveTo(handle, startAt);
            }

            if (!Attach(handle))
            {
                Bass.StreamFree(handle);
                return false;
            }

            _current = handle;
            CurrentTrack = track;
            return true;
        }
    }

    /// <summary>Sets the track after the current one, unless the one set before has started already.</summary>
    /// <param name="track">The track, which is released on failure.</param>
    /// <returns>Whether it follows.</returns>
    public bool TryQueueNext(BassAudioTrack track)
    {
        var handle = track.TakeHandle();
        lock (_gate)
        {
            using var held = new ChannelHold(_queue);
            if (_current == 0 || !RemoveWaitingNext() || !Attach(handle))
            {
                Bass.StreamFree(handle);
                return false;
            }

            _next = handle;
            _nextTrack = track;
            return true;
        }
    }

    /// <summary>Removes the track after the current one.</summary>
    /// <returns><see langword="false"/> if it has started already.</returns>
    public bool ClearNext()
    {
        lock (_gate)
        {
            using var held = new ChannelHold(_queue);
            return RemoveWaitingNext();
        }
    }

    /// <summary>
    /// Moves within the current track. The queue drops a track that was mixed to its end and starts the next one, also
    /// when the end is not heard yet; so both are taken out and put in again.
    /// </summary>
    /// <param name="position">Where to go on.</param>
    public void Seek(TimeSpan position)
    {
        lock (_gate)
        {
            if (_current == 0)
            {
                return;
            }

            using var held = new ChannelHold(_queue);
            var hasNextStarted = HasRunOut(_current);
            Detach(_current);
            Detach(_next);
            MoveTo(_current, position);
            if (hasNextStarted && _next != 0)
            {
                MoveTo(_next, TimeSpan.Zero);
            }

            Attach(_current);
            if (_next != 0 && !Attach(_next))
            {
                FreeNext();
            }
        }
    }

    public void ReleaseAll()
    {
        lock (_gate)
        {
            ReleaseTracks();
        }
    }

    /// <summary>Changes the gain of both tracks; the mixer glides to it.</summary>
    /// <param name="currentDb">The gain of the current track, in dB.</param>
    /// <param name="nextDb">The gain of the next track, in dB.</param>
    public void ChangeGain(double currentDb, double nextDb)
    {
        lock (_gate)
        {
            if (CurrentTrack is { } current)
            {
                ApplyGain(_current, current, currentDb);
            }

            if (_nextTrack is { } next)
            {
                ApplyGain(_next, next, nextDb);
            }
        }
    }

    /// <summary>Sets how loud a track is mixed. Never louder than it is: without peak data that would clip.</summary>
    /// <param name="handle">The track's stream.</param>
    /// <param name="track">The track.</param>
    /// <param name="gainDb">The gain in dB.</param>
    public void ApplyGain(int handle, BassAudioTrack track, double gainDb)
    {
        track.GainDb = Math.Min(gainDb, 0);
        if (!Bass.ChannelSetAttribute(handle, ChannelAttribute.Volume, Math.Pow(10, track.GainDb / 20)))
        {
            // Plays at another level rather than not at all.
            LogFailure("apply ReplayGain", Bass.LastError);
        }
    }

    // Has the tracks' ReplayGain in it, but not the volume, which is applied after the queue.
    // Read on every frame, so a failure only shows as silence; logging it would flood the log.
    public StereoLevel GetLevel() =>
        _current != 0
        && BassMix.ChannelGetLevel(_current, _levels, LevelSeconds, LevelRetrievalFlags.Stereo | LevelRetrievalFlags.VolPan) > 0
            ? new StereoLevel(Math.Clamp(_levels[0], 0, 1), Math.Clamp(_levels[1], 0, 1))
            : default;

    /// <summary>Goes on to the next track once the end of the current one was heard.</summary>
    /// <param name="channel">The source whose end was heard.</param>
    /// <param name="advancedTo">The track that plays now, if there is one.</param>
    /// <returns><see langword="false"/> when the report is out of date: replaced, stopped, or moved back since.</returns>
    public bool Finish(int channel, out IAudioTrack? advancedTo)
    {
        advancedTo = null;
        lock (_gate)
        {
            if (channel != _current || !HasRunOut(channel))
            {
                return false;
            }

            Bass.StreamFree(channel);
            advancedTo = CurrentTrack = _nextTrack;
            _current = _next;
            _next = 0;
            _nextTrack = null;
            return true;
        }
    }

    public void Dispose() => Disconnect();

    // Judged by the decoder's state, not by length, because files whose header claims more audio than they hold
    // (truncated downloads) end early.
    private static bool HasRunOut(int handle) => Bass.ChannelIsActive(handle) == ManagedBass.PlaybackState.Stopped;

    private void MoveTo(int handle, TimeSpan position)
    {
        if (!Bass.ChannelSetPosition(handle, Bass.ChannelSeconds2Bytes(handle, Math.Max(position.TotalSeconds, 0))))
        {
            LogFailure("move to a position", Bass.LastError);
        }
    }

    private bool Attach(int handle)
    {
        if (!BassMix.MixerAddChannel(_queue, handle, SourceFlags))
        {
            LogFailure("add a track to the queue", Bass.LastError);
            return false;
        }

        // Only possible once the stream is a source, and gone when it is taken out.
        if (BassMix.ChannelSetSync(handle, SyncFlags.End, 0, _onEndHeard, IntPtr.Zero) == 0)
        {
            LogFailure("set the end sync", Bass.LastError);
            Detach(handle);
            return false;
        }

        return true;
    }

    // The queue takes out a track by itself once it ended.
    private void Detach(int handle)
    {
        if (handle != 0 && BassMix.ChannelGetMixer(handle) != 0 && !BassMix.MixerRemoveChannel(handle))
        {
            LogFailure("take a track out of the queue", Bass.LastError);
        }
    }

    // The queue starts the next track in the same moment in which the current one runs out.
    private bool RemoveWaitingNext()
    {
        if (_next != 0 && HasRunOut(_current))
        {
            return false;
        }

        FreeNext();
        return true;
    }

    private void FreeNext()
    {
        if (_next != 0)
        {
            Bass.StreamFree(_next);
        }

        _next = 0;
        _nextTrack = null;
    }

    private void ReleaseTracks()
    {
        // The next one first, or it would start.
        FreeNext();
        if (_current != 0)
        {
            Bass.StreamFree(_current);
        }

        _current = 0;
        CurrentTrack = null;
    }

    private void FreeQueue()
    {
        if (_queue != 0)
        {
            Bass.StreamFree(_queue);
        }

        _queue = 0;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "BASS failed to {Operation}: {Error}")]
    private partial void LogFailure(string operation, Errors error);

    /// <summary>Keeps BASS from taking data from a channel until it is disposed.</summary>
    private readonly ref struct ChannelHold
    {
        private readonly int _channel;

        public ChannelHold(int channel)
        {
            _channel = channel;
            Bass.ChannelLock(channel, true);
        }

        public void Dispose() => Bass.ChannelLock(_channel, false);
    }
}
