using System.Diagnostics.CodeAnalysis;
using ManagedBass;
using ManagedBass.Mix;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// Gapless playback through one BASSmix mixer: tracks are decoding streams plugged into the mixer, and the next
/// track waits in the mixer paused until the current one runs out.
/// </summary>
/// <remarks>
/// <para>
/// Create on the UI thread: events are posted to the <see cref="SynchronizationContext"/> current at creation.
/// </para>
/// <para>
/// Two threads touch the handoff. The mixtime end sync runs on the BASS mixing thread the instant the mixing
/// source runs out of data; it must not block, so it only flips <see cref="_nextState"/> with a compare-exchange
/// and unpauses the next source. Everything else runs on the UI thread under <see cref="_gate"/>. The "heard" end
/// sync (non-mixtime, delayed by BASSmix until the end is actually audible) posts to the UI thread, which then
/// makes the next track current and raises the events.
/// </para>
/// </remarks>
internal sealed partial class BassAudioEngine : IAudioEngine, IDisposable
{
    private const int DefaultDevice = -1;
    private const int DefaultSampleRate = 44100;
    private const int OutputChannelCount = 2;

    // Long enough to avoid a click on pause/resume, short enough to feel instant.
    private const int FadeMilliseconds = 40;

    // How much audio a level reading looks at: a little over one 60 Hz frame, so no beat falls between two readings.
    private const float LevelSeconds = 0.02f;

    // What BASS functions returning flags give back on failure.
    private const int BassFailure = -1;

    // States of the queued next source.
    private const int NoNext = 0;
    private const int NextWaiting = 1;
    private const int NextCommitted = 2;

    // Held by Seek on the UI thread so the mixtime callback cannot commit while the current track is moved.
    private const int NextParked = 3;

    // Prescan reads the whole file once so seeking in VBR files is exact.
    private const BassFlags SourceStreamFlags = BassFlags.Decode | BassFlags.Float | BassFlags.Prescan;

    // NoRampin keeps track joins sample-exact. Position and syncs of mixer sources already account for the
    // playback buffer, so no MixerChanBuffer is needed.
    private const BassFlags MixerSourceFlags = BassFlags.MixerChanNoRampin | BassFlags.MixerChanDownMix;

    private static readonly string[] PluginFileNames =
        ["bassflac.dll", "bassopus.dll", "bassape.dll", "basswv.dll", "bassalac.dll"];

    private readonly object _gate = new();
    private readonly SynchronizationContext? _eventContext;
    private readonly ILogger<BassAudioEngine> _logger;

    // BASS holds raw pointers to these callbacks; keeping them in fields stops the GC from collecting them.
    private readonly SyncProcedure _onSourceEndMixtime;
    private readonly SyncProcedure _onSourceEndHeard;
    private readonly SyncProcedure _onFadeFinished;

    // Reused, as levels are read on every frame.
    private readonly float[] _levels = new float[OutputChannelCount];

    private readonly int _mixer;
    private readonly string _unavailableReason;

    // UI thread only (under _gate): the source the user hears, and the opened track for the queued next source.
    private int _current;
    private IAudioTrack? _nextTrack;

    // Shared with the mixtime callback; written with Interlocked or Volatile only.
    private int _nextSource;
    private int _nextState;
    private int _mixingSource;
    private int _exhaustedSource;
    private int _pauseRequested;

    private bool _isPaused;
    private double _volume = 1;

    public BassAudioEngine(ILogger<BassAudioEngine> logger)
        : this(logger, DefaultDevice)
    {
    }

    /// <summary>Lets tests use BASS's silent "no sound" device (0), where playback still advances.</summary>
    internal BassAudioEngine(ILogger<BassAudioEngine> logger, int device)
    {
        _logger = logger;
        _eventContext = SynchronizationContext.Current;
        _onSourceEndMixtime = OnSourceEndMixtime;
        _onSourceEndHeard = OnSourceEndHeard;
        _onFadeFinished = OnFadeFinished;

        _mixer = InitializeOutput(device, out _unavailableReason);
    }

    public event EventHandler<AudioTrackEventArgs>? TrackAdvanced;

    public event EventHandler? PlaybackEnded;

    public PlayerState State =>
        _current == 0 ? PlayerState.Stopped : _isPaused ? PlayerState.Paused : PlayerState.Playing;

    public TimeSpan Position
    {
        get
        {
            var current = _current;
            if (current == 0)
            {
                return TimeSpan.Zero;
            }

            var bytes = BassMix.ChannelGetPosition(current, PositionFlags.Bytes);
            return bytes < 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(Bass.ChannelBytes2Seconds(current, bytes));
        }
    }

    public TimeSpan Duration => _current == 0 ? TimeSpan.Zero : GetLength(_current);

    /// <summary>Gets whether the queued next track has started mixing (test seam for handoff timing).</summary>
    internal bool IsNextCommitted => Volatile.Read(ref _nextState) == NextCommitted;

    /// <summary>Gets whether the mixing track ran out with nothing to hand over to (test seam).</summary>
    internal bool IsMixingSourceExhausted
    {
        get
        {
            var exhausted = Volatile.Read(ref _exhaustedSource);
            return exhausted != 0 && exhausted == Volatile.Read(ref _mixingSource);
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 1);
            if (_mixer != 0 && !_isPaused)
            {
                SetMixerVolume(_volume);
            }
        }
    }

    public bool TryOpen(
        string path,
        double gainDb,
        [NotNullWhen(true)] out IAudioTrack? track,
        [NotNullWhen(false)] out string? error)
    {
        track = null;
        if (_mixer == 0)
        {
            error = _unavailableReason;
            return false;
        }

        var handle = Bass.CreateStream(path, 0, 0, SourceStreamFlags);
        if (handle == 0)
        {
            error = $"BASS error {Bass.LastError}";
            return false;
        }

        if (!Bass.ChannelSetAttribute(handle, ChannelAttribute.Volume, GainToVolume(gainDb)))
        {
            // Plays at full level rather than not at all.
            LogBassFailure("apply ReplayGain", Bass.LastError);
        }

        track = new BassAudioTrack(handle, GetLength(handle));
        error = null;
        return true;
    }

    public bool Play(IAudioTrack track, TimeSpan startAt)
    {
        var handle = TakeHandle(track);
        lock (_gate)
        {
            ReleaseAllSources();

            // Positioned before it joins the mixer, so nothing from the start of the track is heard.
            if (startAt > TimeSpan.Zero
                && !Bass.ChannelSetPosition(handle, Bass.ChannelSeconds2Bytes(handle, startAt.TotalSeconds)))
            {
                LogBassFailure("move to the resume position", Bass.LastError);
            }

            // Pause first so the update thread cannot mix a block of the new track into the old buffer.
            Bass.ChannelPause(_mixer);
            if (!AttachSource(handle, startPaused: false))
            {
                Bass.StreamFree(handle);
                return false;
            }

            _current = handle;
            Volatile.Write(ref _mixingSource, handle);
            Volatile.Write(ref _exhaustedSource, 0);
            _isPaused = false;
            Volatile.Write(ref _pauseRequested, 0);
            SetMixerVolume(_volume);

            // Restart flushes whatever the previous track left in the mixer's playback buffer.
            if (!Bass.ChannelPlay(_mixer, Restart: true))
            {
                LogBassFailure("start output", Bass.LastError);
                ReleaseAllSources();
                return false;
            }

            return true;
        }
    }

    public bool TryQueueNext(IAudioTrack track)
    {
        var handle = TakeHandle(track);
        lock (_gate)
        {
            if (_current == 0 || !ClearWaitingNext() || !AttachSource(handle, startPaused: true))
            {
                Bass.StreamFree(handle);
                return false;
            }

            _nextTrack = track;
            Volatile.Write(ref _nextSource, handle);
            return ArmNextSource();
        }
    }

    public bool ClearNext()
    {
        lock (_gate)
        {
            return ClearWaitingNext();
        }
    }

    // The mixer's own level leaves out its volume (the user's volume and fades) but has the tracks' ReplayGain in it.
    // Read on every frame, so a failure only shows as silence; logging it would flood the log.
    public StereoLevel GetLevel() =>
        State == PlayerState.Playing && Bass.ChannelGetLevel(_mixer, _levels, LevelSeconds, LevelRetrievalFlags.Stereo)
            ? new StereoLevel(Math.Clamp(_levels[0], 0, 1), Math.Clamp(_levels[1], 0, 1))
            : default;

    public void Pause()
    {
        lock (_gate)
        {
            if (_current == 0 || _isPaused)
            {
                return;
            }

            _isPaused = true;
            Volatile.Write(ref _pauseRequested, 1);
            if (!Bass.ChannelSlideAttribute(_mixer, ChannelAttribute.Volume, 0, FadeMilliseconds))
            {
                // No fade possible: pause hard rather than keep playing.
                LogBassFailure("fade out", Bass.LastError);
                Bass.ChannelPause(_mixer);
            }
        }
    }

    public void Resume()
    {
        lock (_gate)
        {
            if (_current == 0 || !_isPaused)
            {
                return;
            }

            _isPaused = false;
            Volatile.Write(ref _pauseRequested, 0);
            if (!Bass.ChannelPlay(_mixer))
            {
                LogBassFailure("resume output", Bass.LastError);
            }

            if (!Bass.ChannelSlideAttribute(_mixer, ChannelAttribute.Volume, (float)_volume, FadeMilliseconds))
            {
                SetMixerVolume(_volume);
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            ReleaseAllSources();
            _isPaused = false;
            if (_mixer != 0)
            {
                Bass.ChannelStop(_mixer);
            }
        }
    }

    public void Seek(TimeSpan position)
    {
        lock (_gate)
        {
            if (_current == 0)
            {
                return;
            }

            // Park the next track so the mixtime sync cannot start it mid-seek; if it already started, hold it back.
            var hasNext = Volatile.Read(ref _nextState) != NoNext;
            if (hasNext
                && Interlocked.Exchange(ref _nextState, NextParked) == NextCommitted
                && !RewindNextSource())
            {
                hasNext = false;
            }

            // From here a re-exhaustion of the current track (seeking into its last moments) is recorded.
            Volatile.Write(ref _mixingSource, _current);
            Interlocked.Exchange(ref _exhaustedSource, 0);

            var bytes = Bass.ChannelSeconds2Bytes(_current, Math.Max(position.TotalSeconds, 0));
            if (!BassMix.ChannelSetPosition(_current, bytes, PositionFlags.Bytes | PositionFlags.MixerReset))
            {
                LogBassFailure("seek", Bass.LastError);
            }

            if (hasNext)
            {
                ArmNextSource();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            ReleaseAllSources();
            if (_mixer != 0)
            {
                Bass.StreamFree(_mixer);
                Bass.Free();
            }
        }
    }

    // Converts dB to a linear volume. Capped at 1: boosting quiet tracks would clip without peak data.
    private static float GainToVolume(double gainDb) => (float)Math.Min(Math.Pow(10, gainDb / 20), 1);

    private static int TakeHandle(IAudioTrack track) =>
        track is BassAudioTrack bassTrack
            ? bassTrack.TakeHandle()
            : throw new ArgumentException("The track was not opened by this engine.", nameof(track));

    private static TimeSpan GetLength(int handle)
    {
        var bytes = Bass.ChannelGetLength(handle);
        return bytes < 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(Bass.ChannelBytes2Seconds(handle, bytes));
    }

    private static void FreeSource(int handle)
    {
        if (handle != 0)
        {
            Bass.StreamFree(handle);
        }
    }

    // True when the decoder has run out of data, i.e. a heard end sync for it is current rather than stale
    // (seeked back after the end was mixed). Judged by decoder state, not by length, because files whose header
    // claims more audio than they hold (truncated downloads) end early.
    private static bool HasRunOut(int handle) =>
        Bass.ChannelIsActive(handle) == ManagedBass.PlaybackState.Stopped;

    private int InitializeOutput(int device, out string unavailableReason)
    {
        if (!Bass.Init(device, DefaultSampleRate, DeviceInitFlags.Default, IntPtr.Zero, IntPtr.Zero)
            && Bass.LastError != Errors.Already)
        {
            unavailableReason = $"No audio output (BASS error {Bass.LastError})";
            LogOutputUnavailable(Bass.LastError);
            return 0;
        }

        LoadPlugins();

        var sampleRate = Bass.GetInfo(out var info) && info.SampleRate > 0 ? info.SampleRate : DefaultSampleRate;
        var mixer = BassMix.CreateMixerStream(sampleRate, OutputChannelCount, BassFlags.Float | BassFlags.MixerNonStop);
        if (mixer == 0)
        {
            unavailableReason = $"Could not create the mixer (BASS error {Bass.LastError})";
            LogOutputUnavailable(Bass.LastError);
            return 0;
        }

        if (Bass.ChannelSetSync(mixer, SyncFlags.Slided, 0, _onFadeFinished, IntPtr.Zero) == 0)
        {
            // Without it a fade-out would never pause the mixer; the track would run on silently.
            LogBassFailure("set fade sync", Bass.LastError);
        }

        LogOutputReady(sampleRate);
        unavailableReason = "";
        return mixer;
    }

    private void LoadPlugins()
    {
        foreach (var fileName in PluginFileNames)
        {
            var path = Path.Join(AppContext.BaseDirectory, fileName);
            if (File.Exists(path) && Bass.PluginLoad(path) == 0)
            {
                LogPluginFailed(fileName, Bass.LastError);
            }
        }
    }

    // A 0 ms slide replaces a fade still in progress; a plain attribute set is not documented to.
    private void SetMixerVolume(double volume)
    {
        if (!Bass.ChannelSlideAttribute(_mixer, ChannelAttribute.Volume, (float)volume, 0))
        {
            LogBassFailure("set volume", Bass.LastError);
        }
    }

    private bool AttachSource(int handle, bool startPaused)
    {
        var flags = startPaused ? MixerSourceFlags | BassFlags.MixerChanPause : MixerSourceFlags;
        if (!BassMix.MixerAddChannel(_mixer, handle, flags))
        {
            LogBassFailure("add track to mixer", Bass.LastError);
            return false;
        }

        // Syncs can only be set once the stream is a mixer source.
        if (BassMix.ChannelSetSync(handle, SyncFlags.End | SyncFlags.Mixtime, 0, _onSourceEndMixtime, IntPtr.Zero) == 0
            || BassMix.ChannelSetSync(handle, SyncFlags.End, 0, _onSourceEndHeard, IntPtr.Zero) == 0)
        {
            LogBassFailure("set end sync", Bass.LastError);
            BassMix.MixerRemoveChannel(handle);
            return false;
        }

        return true;
    }

    // Frees a queued next source that has not started. False if it already started (committed).
    private bool ClearWaitingNext()
    {
        var state = Interlocked.CompareExchange(ref _nextState, NoNext, NextWaiting);
        if (state == NextCommitted)
        {
            return false;
        }

        if (state == NextWaiting)
        {
            FreeSource(Interlocked.Exchange(ref _nextSource, 0));
        }

        _nextTrack = null;
        return true;
    }

    // Makes the attached, paused _nextSource wait for the mixing source to run out. If it already has, starts
    // the next source now: the mixtime callback records an exhausted source before trying to commit, and we
    // publish NextWaiting before reading it, so a source that just ran out is caught by one side or the other.
    private bool ArmNextSource()
    {
        Interlocked.Exchange(ref _nextState, NextWaiting);
        if (Volatile.Read(ref _exhaustedSource) != Volatile.Read(ref _mixingSource)
            || Interlocked.CompareExchange(ref _nextState, NextCommitted, NextWaiting) != NextWaiting
            || StartNextSource(Volatile.Read(ref _nextSource)))
        {
            return true;
        }

        // Committed but stuck paused would mean silence with no end; give the track back instead.
        LogBassFailure("start the next track", Bass.LastError);
        DropNextSource();
        return false;
    }

    // The next track already started mixing (seek in the current track's last moments): pause and rewind it so it
    // can wait for the current track's new end. False if it could not be held back and was dropped instead.
    private bool RewindNextSource()
    {
        var next = Volatile.Read(ref _nextSource);
        if ((int)BassMix.ChannelFlags(next, BassFlags.MixerChanPause, BassFlags.MixerChanPause) == BassFailure)
        {
            // Dropping it beats playing two tracks at once.
            LogBassFailure("re-pause the next track", Bass.LastError);
            DropNextSource();
            return false;
        }

        if (!BassMix.ChannelSetPosition(next, 0, PositionFlags.Bytes | PositionFlags.MixerReset))
        {
            LogBassFailure("rewind the next track", Bass.LastError);
        }

        return true;
    }

    private void DropNextSource()
    {
        Volatile.Write(ref _mixingSource, _current);
        Interlocked.Exchange(ref _nextState, NoNext);
        FreeSource(Interlocked.Exchange(ref _nextSource, 0));
        _nextTrack = null;
    }

    // Also called from the mixtime callback, so it must not log; callers on the UI thread check the result.
    private bool StartNextSource(int handle)
    {
        Volatile.Write(ref _mixingSource, handle);
        return (int)BassMix.ChannelFlags(handle, BassFlags.Default, BassFlags.MixerChanPause) != BassFailure;
    }

    private void ReleaseAllSources()
    {
        // Leave the state first so a mixtime callback in flight cannot start a source being freed.
        Interlocked.Exchange(ref _nextState, NoNext);
        FreeSource(Interlocked.Exchange(ref _nextSource, 0));
        _nextTrack = null;
        FreeSource(_current);
        _current = 0;
        Volatile.Write(ref _mixingSource, 0);
        Volatile.Write(ref _exhaustedSource, 0);
    }

    // Mixtime: runs on the BASS mixing thread the instant the mixing source's data runs out.
    // No locks, logging, allocation or UI access here: only start the waiting track.
    private void OnSourceEndMixtime(int sync, int channel, int data, IntPtr user)
    {
        if (channel != Volatile.Read(ref _mixingSource))
        {
            return;
        }

        // Recorded before trying to commit; see TryQueueNext for why the order matters.
        Interlocked.Exchange(ref _exhaustedSource, channel);
        if (Interlocked.CompareExchange(ref _nextState, NextCommitted, NextWaiting) == NextWaiting)
        {
            StartNextSource(Volatile.Read(ref _nextSource));
        }
    }

    // Runs on the BASS sync thread once the end of the track is actually heard; hands over to the UI thread.
    private void OnSourceEndHeard(int sync, int channel, int data, IntPtr user) =>
        Post(() => HandleSourceFinished(channel));

    private void OnFadeFinished(int sync, int channel, int data, IntPtr user)
    {
        if (Volatile.Read(ref _pauseRequested) == 0)
        {
            return;
        }

        Bass.ChannelPause(_mixer);

        // Resume may have run between the check and the pause; undo the pause if so.
        if (Volatile.Read(ref _pauseRequested) == 0)
        {
            Bass.ChannelPlay(_mixer);
        }
    }

    private void HandleSourceFinished(int channel)
    {
        IAudioTrack? advancedTo = null;
        lock (_gate)
        {
            // Replaced by Play or Stop, or seeked back after its end was mixed.
            if (channel != _current || !HasRunOut(channel))
            {
                return;
            }

            Bass.StreamFree(channel);
            if (Volatile.Read(ref _nextState) == NextCommitted)
            {
                _current = Interlocked.Exchange(ref _nextSource, 0);
                advancedTo = _nextTrack;
                _nextTrack = null;
                Interlocked.Exchange(ref _nextState, NoNext);
            }
            else
            {
                _current = 0;
                ReleaseAllSources();
            }
        }

        if (advancedTo is not null)
        {
            TrackAdvanced?.Invoke(this, new AudioTrackEventArgs(advancedTo));
        }
        else
        {
            PlaybackEnded?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Post(Action action)
    {
        if (_eventContext is null)
        {
            action();
        }
        else
        {
            _eventContext.Post(_ => action(), null);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Audio output ready at {SampleRate} Hz")]
    private partial void LogOutputReady(int sampleRate);

    [LoggerMessage(Level = LogLevel.Error, Message = "Audio output unavailable: BASS error {Error}")]
    private partial void LogOutputUnavailable(Errors error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not load BASS plugin {FileName}: {Error}")]
    private partial void LogPluginFailed(string fileName, Errors error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "BASS failed to {Operation}: {Error}")]
    private partial void LogBassFailure(string operation, Errors error);
}
