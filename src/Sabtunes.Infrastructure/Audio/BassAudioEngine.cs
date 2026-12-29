using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using ManagedBass;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Infrastructure.Audio.Output;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// Plays tracks without gaps: a <see cref="SourceQueue"/> joins them, and an <see cref="IAudioOutput"/> brings them to
/// the device. The output is opened by the first track that needs it, and again when the sample rate has to change.
/// </summary>
/// <remarks>
/// <para>
/// Create on the UI thread: events are posted to the <see cref="SynchronizationContext"/> current at creation.
/// </para>
/// <para>
/// Everything runs on the UI thread except opening and closing outputs, which can take seconds. Those run on the
/// thread pool one after the other, under <see cref="_opening"/>. Each request to play, stop or change the output bumps
/// <see cref="_version"/>, and an opening that is out of date gives up.
/// </para>
/// </remarks>
internal sealed partial class BassAudioEngine : IAudioEngine, IDisposable
{
    // Prescan reads the whole file once so seeking in VBR files is exact.
    private const BassFlags SourceStreamFlags = BassFlags.Decode | BassFlags.Float | BassFlags.Prescan;

    // Lets Windows or the driver finish before the device is opened again.
    private static readonly TimeSpan ReopenDelay = TimeSpan.FromMilliseconds(300);

    private readonly object _opening = new();
    private readonly SynchronizationContext? _eventContext;
    private readonly IAudioOutputFactory _outputs;
    private readonly IDeviceWatcher _watcher;
    private readonly ILogger<BassAudioEngine> _logger;
    private readonly SourceQueue _sources;

    // Outputs to be closed; whoever holds _opening next does it.
    private readonly ConcurrentQueue<IAudioOutput> _retired = new();

    // Set under _opening, taken away by the UI thread.
    private IAudioOutput? _output;
    private OutputProblem? _outputProblem;

    // Kept while the same output is opened again; another choice gets a new one.
    private DeviceInUse _device = CreateDeviceInUse(new OutputChoice());

    // Whether whoever closes the retired outputs lets go of the ASIO driver, too.
    private volatile bool _isDriverReleaseDue;

    private int _version;
    private bool _isOutputWanted;
    private bool _isPaused;
    private double _volume = 1;

    /// <summary>Initializes a new instance of the <see cref="BassAudioEngine"/> class.</summary>
    /// <param name="runtime">Has BASS running, which everything here depends on.</param>
    /// <param name="outputs">Opens devices.</param>
    /// <param name="watcher">Reports when a device is unplugged.</param>
    /// <param name="logger">The logger.</param>
    public BassAudioEngine(
        BassRuntime runtime, IAudioOutputFactory outputs, IDeviceWatcher watcher, ILogger<BassAudioEngine> logger)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        _eventContext = SynchronizationContext.Current;
        _outputs = outputs;
        _watcher = watcher;
        _logger = logger;
        _sources = new SourceQueue(logger);
        _sources.EndHeard += channel => Post(() => FinishSource(channel));
        _watcher.Noticed += OnDeviceNoticed;
    }

    public event EventHandler<AudioTrackEventArgs>? TrackAdvanced;

    public event EventHandler? PlaybackEnded;

    public event EventHandler<OutputInterruptedEventArgs>? OutputInterrupted;

    public OutputChoice Output { get; private set; } = new();

    public OutputProblem? OutputProblem => _outputProblem;

    public SignalPath? Signal =>
        _output is { } output && _sources.CurrentTrack is { } track
            ? new SignalPath
            {
                SourceSampleRate = track.SampleRate,
                SourceBits = track.BitsPerSample,
                SourceChannels = track.Channels,
                Kind = output.Choice.Kind,
                OutputSampleRate = output.SampleRate,
                OutputBits = output.BitsPerSample,
                GainDb = track.GainDb,
            }
            : null;

    public PlayerState State =>
        _sources.CurrentTrack is null ? PlayerState.Stopped : _isPaused ? PlayerState.Paused : PlayerState.Playing;

    public TimeSpan Position => _sources.Position;

    public TimeSpan Duration => _sources.CurrentTrack?.Duration ?? TimeSpan.Zero;

    /// <summary>Gets whether all of the current track was mixed, though its end is not heard yet (test seam).</summary>
    internal bool HasCurrentRunOut => _sources.HasCurrentRunOut;

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 1);
            if (!_isPaused)
            {
                _output?.SetVolume(_volume);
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
        BassRuntime.UseForDecoding();
        var handle = Bass.CreateStream(path, 0, 0, SourceStreamFlags);
        if (handle == 0)
        {
            error = $"BASS error {Bass.LastError}";
            return false;
        }

        if (!Bass.ChannelGetInfo(handle, out var info) || info.Frequency <= 0)
        {
            error = $"BASS error {Bass.LastError}";
            Bass.StreamFree(handle);
            return false;
        }

        var bytes = Bass.ChannelGetLength(handle);
        var length = bytes < 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(Bass.ChannelBytes2Seconds(handle, bytes));
        var opened = new BassAudioTrack(handle, length, info);
        _sources.ApplyGain(handle, opened, gainDb);
        track = opened;
        error = null;
        return true;
    }

    public void UseOutput(OutputChoice output)
    {
        if (output != Output)
        {
            _device = CreateDeviceInUse(output);
        }

        Output = output;
        _outputProblem = null;
        CloseOutput();
    }

    public Task<PlayOutcome> PlayAsync(IAudioTrack track, TimeSpan startAt)
    {
        var opened = Opened(track);
        var version = Interlocked.Increment(ref _version);
        _isOutputWanted = true;
        return _output is { } output && IsRight(output, opened.SampleRate)
            ? Task.FromResult(Start(output, opened, startAt))
            : OpenAndStartAsync(opened, startAt, version);
    }

    public bool TryQueueNext(IAudioTrack track)
    {
        var opened = Opened(track);
        if (_output is { } output && output.Suits(opened.SampleRate))
        {
            return _sources.TryQueueNext(opened);
        }

        opened.Dispose();
        _sources.ClearNext();
        return false;
    }

    public bool ClearNext() => _sources.ClearNext();

    public void ChangeGain(double currentDb, double nextDb) => _sources.ChangeGain(currentDb, nextDb);

    public StereoLevel GetLevel() => State == PlayerState.Playing ? _sources.GetLevel() : default;

    public void Pause()
    {
        if (State == PlayerState.Playing)
        {
            _isPaused = true;
            _output?.Pause();
        }
    }

    public void Resume()
    {
        if (State == PlayerState.Paused)
        {
            _isPaused = false;
            if (_output is { } output && !output.Resume(_volume))
            {
                ReportStandstill(output);
            }
        }
    }

    public void Stop()
    {
        if (_output is null or { Choice.Kind: not OutputKind.Shared })
        {
            CloseOutput();
            return;
        }

        Interlocked.Increment(ref _version);
        _isOutputWanted = false;
        _sources.ReleaseAll();
        _isPaused = false;
        _output.Stop();
    }

    public void Seek(TimeSpan position)
    {
        if (State != PlayerState.Stopped)
        {
            _sources.Seek(position);
            if (_output is { } output && !output.Flush())
            {
                ReportStandstill(output);
            }
        }
    }

    public void Dispose()
    {
        _watcher.Noticed -= OnDeviceNoticed;
        Interlocked.Increment(ref _version);
        _sources.Dispose();
        lock (_opening)
        {
            RetireOutput();
            _isDriverReleaseDue = true;
            CloseRetired();
        }
    }

    private static BassAudioTrack Opened(IAudioTrack track) =>
        track as BassAudioTrack ?? throw new ArgumentException("The track was not opened by this engine.", nameof(track));

    private static DeviceInUse CreateDeviceInUse(OutputChoice choice) =>
        new(choice.Kind != OutputKind.Asio && choice.DeviceId.Length == 0, TimeProvider.System);

    private bool IsRight(IAudioOutput output, int sampleRate) => output.Choice == Output && output.Suits(sampleRate);

    private PlayOutcome Start(IAudioOutput output, BassAudioTrack track, TimeSpan startAt)
    {
        _isPaused = false;

        output.Hold();
        if (!_sources.Connect(output.Mixer, output.SampleRate) || !_sources.Start(track, startAt))
        {
            track.Dispose();
            return PlayOutcome.TrackFailed;
        }

        if (output.Start(_volume))
        {
            return PlayOutcome.Started;
        }

        _outputProblem = new OutputProblem(OutputProblemKind.Failed, output.DeviceName);
        CloseOutput();
        return PlayOutcome.OutputFailed;
    }

    private async Task<PlayOutcome> OpenAndStartAsync(BassAudioTrack track, TimeSpan startAt, int version)
    {
        _sources.Disconnect();
        RetireOutput();
        var choice = Output;
        var device = _device;
        await Task.Run(() => OpenOutput(choice, device, track.SampleRate, version)).ConfigureAwait(true);
        if (version != Volatile.Read(ref _version))
        {
            track.Dispose();
            if (!_isOutputWanted)
            {
                CloseOutput();
            }

            return PlayOutcome.Superseded;
        }

        if (_output is { } output)
        {
            return Start(output, track, startAt);
        }

        track.Dispose();
        return PlayOutcome.OutputFailed;
    }

    private void OpenOutput(OutputChoice choice, DeviceInUse device, int sampleRate, int version)
    {
        lock (_opening)
        {
            CloseRetired();
            if (version != Volatile.Read(ref _version))
            {
                return;
            }

            // Left by an opening that is out of date.
            if (_output is { } ready)
            {
                if (ready.Choice == choice && ready.Suits(sampleRate))
                {
                    return;
                }

                RetireOutput();
                CloseRetired();
            }

            if (_outputs.TryOpen(choice, sampleRate, out var opened, out _outputProblem))
            {
                opened.ReopenNeeded += () => _ = AskToReopenAsync(opened, OutputInterruption.ReopenNeeded);
                device.Use(opened.EndpointId);
                _output = opened;
            }
        }
    }

    private void CloseOutput()
    {
        Interlocked.Increment(ref _version);
        _isOutputWanted = false;
        _isPaused = false;
        _sources.Disconnect();
        RetireOutput();
        _isDriverReleaseDue = true;
        _ = Task.Run(CloseInBackground);
    }

    private void CloseInBackground()
    {
        try
        {
            lock (_opening)
            {
                CloseRetired();
            }
        }
        catch (Exception ex)
        {
            // The top of this background work: the next output still has to open.
            LogNotClosed(ex);
        }
    }

    private void RetireOutput()
    {
        if (Interlocked.Exchange(ref _output, null) is { } output)
        {
            _retired.Enqueue(output);
        }
    }

    private void CloseRetired()
    {
        while (_retired.TryDequeue(out var output))
        {
            output.Dispose();
        }

        if (_isDriverReleaseDue)
        {
            _isDriverReleaseDue = false;
            _outputs.ReleaseDriver();
        }
    }

    // On the watcher's thread: whatever plays through a lost device must not be heard on the next one Windows picks.
    private void OnDeviceNoticed(DeviceNotice notice)
    {
        var device = _device;
        var output = _output;
        var fate = device.Take(notice);
        if (fate == DeviceFate.Lost)
        {
            output?.Stop();
            LogDeviceLost(notice.DeviceName);
            Post(() => ReportLoss(device, notice.DeviceName));
        }
        else if (fate == DeviceFate.Moved && output is { Choice.Kind: not OutputKind.Shared })
        {
            _ = AskToReopenAsync(output, OutputInterruption.DeviceMoved);
        }
    }

    // Also when nothing plays right now: a track or the device may be opening, and must not go on elsewhere.
    private void ReportLoss(DeviceInUse device, string deviceName)
    {
        if (_device == device)
        {
            OutputInterrupted?.Invoke(this, new OutputInterruptedEventArgs(OutputInterruption.DeviceLost, deviceName));
        }
    }

    private async Task AskToReopenAsync(IAudioOutput output, OutputInterruption reason)
    {
        await Task.Delay(ReopenDelay).ConfigureAwait(false);
        Post(() => Interrupt(output, reason));
    }

    // The device does not go on, for example after the computer slept. Opening it again helps or tells why not.
    private void ReportStandstill(IAudioOutput output) => Post(() => Interrupt(output, OutputInterruption.ReopenNeeded));

    private void Interrupt(IAudioOutput output, OutputInterruption reason)
    {
        // Not when it was closed or replaced since.
        if (_output == output)
        {
            OutputInterrupted?.Invoke(this, new OutputInterruptedEventArgs(reason, output.DeviceName));
        }
    }

    private void FinishSource(int channel)
    {
        if (!_sources.Finish(channel, out var advancedTo))
        {
            return;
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not close an output")]
    private partial void LogNotClosed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Device} is gone while it was in use")]
    private partial void LogDeviceLost(string device);
}
