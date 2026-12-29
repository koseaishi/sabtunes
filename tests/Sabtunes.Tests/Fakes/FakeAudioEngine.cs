using System.Diagnostics.CodeAnalysis;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// A scripted audio engine. Tests move it along with <see cref="SimulateAdvance"/> and <see cref="SimulateEnd"/>,
/// then call the service's handler themselves so they can await it; the events are never raised.
/// </summary>
internal sealed class FakeAudioEngine : IAudioEngine, IDisposable
{
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(5);

    private readonly ManualResetEventSlim _openGate = new(initialState: false);

    private int _openCount;

    // Of the start whose device is still opening.
    private TaskCompletionSource<PlayOutcome>? _opening;

    public event EventHandler<AudioTrackEventArgs>? TrackAdvanced
    {
        add { }
        remove { }
    }

    public event EventHandler? PlaybackEnded
    {
        add { }
        remove { }
    }

    public event EventHandler<OutputInterruptedEventArgs>? OutputInterrupted
    {
        add { }
        remove { }
    }

    public OutputChoice Output { get; private set; } = new();

    /// <summary>Gets how often an output was chosen, which lets go of the device each time.</summary>
    public int OutputUses { get; private set; }

    /// <summary>Gets or sets what keeps every track from starting.</summary>
    public OutputProblem? OutputProblem { get; set; }

    /// <summary>Gets or sets a value indicating whether the device takes until <see cref="FinishOpening"/> to open.</summary>
    public bool IsSlowToStart { get; set; }

    public SignalPath? Signal { get; set; }

    /// <summary>Gets the gains last given to the current and the queued track.</summary>
    public (double Current, double Next) Gains { get; private set; }

    public HashSet<string> UnplayablePaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets paths whose open blocks until <see cref="ReleaseOpens"/>, to stage slow-drive races.</summary>
    public HashSet<string> SlowPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<FakeAudioTrack> Played { get; } = [];

    public FakeAudioTrack? QueuedNext { get; private set; }

    /// <summary>Gets or sets whether the queued track has "already started" and can no longer be replaced.</summary>
    public bool NextCommitted { get; set; }

    public TimeSpan? LastSeek { get; private set; }

    public PlayerState State { get; private set; } = PlayerState.Stopped;

    public TimeSpan Position { get; set; }

    public TimeSpan Duration => TimeSpan.FromMinutes(3);

    public double Volume { get; set; } = 1;

    public StereoLevel GetLevel() => default;

    public void ReleaseOpens() => _openGate.Set();

    /// <summary>Gets how many files were opened.</summary>
    public int OpenCount => Volatile.Read(ref _openCount);

    public bool TryOpen(
        string path,
        double gainDb,
        [NotNullWhen(true)] out IAudioTrack? track,
        [NotNullWhen(false)] out string? error)
    {
        Interlocked.Increment(ref _openCount);
        if (SlowPaths.Contains(path) && !_openGate.Wait(GateTimeout))
        {
            throw new TimeoutException($"Test never released the open of {path}.");
        }

        if (UnplayablePaths.Contains(path))
        {
            track = null;
            error = "unplayable";
            return false;
        }

        track = new FakeAudioTrack(path, gainDb);
        error = null;
        return true;
    }

    public TimeSpan LastStartAt { get; private set; }

    public void UseOutput(OutputChoice output)
    {
        Output = output;
        OutputUses++;
        Stop();
        Position = TimeSpan.Zero;
    }

    public void ChangeGain(double currentDb, double nextDb) => Gains = (currentDb, nextDb);

    public async Task<PlayOutcome> PlayAsync(IAudioTrack track, TimeSpan startAt)
    {
        if (IsSlowToStart)
        {
            Stop();
            _opening = new TaskCompletionSource<PlayOutcome>();
            if (await _opening.Task.ConfigureAwait(true) == PlayOutcome.Superseded)
            {
                return PlayOutcome.Superseded;
            }
        }

        if (OutputProblem is not null)
        {
            Stop();
            return PlayOutcome.OutputFailed;
        }

        DropNext();
        LastStartAt = startAt;
        Played.Add((FakeAudioTrack)track);
        State = PlayerState.Playing;
        return PlayOutcome.Started;
    }

    /// <summary>Waits until a track is held back by its device.</summary>
    /// <returns>A task that completes then.</returns>
    public async Task WaitForOpeningAsync()
    {
        var deadline = DateTime.UtcNow + GateTimeout;
        while (_opening is null or { Task.IsCompleted: true })
        {
            Assert.True(DateTime.UtcNow < deadline, "Nothing came to open the device.");
            await Task.Delay(1);
        }
    }

    /// <summary>Has the device open, so that the held back track starts.</summary>
    public void FinishOpening()
    {
        IsSlowToStart = false;
        _opening?.TrySetResult(PlayOutcome.Started);
    }

    public bool TryQueueNext(IAudioTrack track)
    {
        var fake = (FakeAudioTrack)track;
        if (State == PlayerState.Stopped || !ClearNext())
        {
            fake.Dispose();
            return false;
        }

        QueuedNext = fake;
        return true;
    }

    public bool ClearNext()
    {
        if (NextCommitted)
        {
            return false;
        }

        DropNext();
        return true;
    }

    public void Pause() => State = PlayerState.Paused;

    public void Resume() => State = PlayerState.Playing;

    public void Stop()
    {
        _opening?.TrySetResult(PlayOutcome.Superseded);
        DropNext();
        State = PlayerState.Stopped;
    }

    public void Seek(TimeSpan position) => LastSeek = position;

    /// <summary>Makes the queued track current, as the engine does before raising TrackAdvanced.</summary>
    public FakeAudioTrack SimulateAdvance()
    {
        var next = QueuedNext ?? throw new InvalidOperationException("Nothing queued.");
        QueuedNext = null;
        NextCommitted = false;
        Played.Add(next);
        return next;
    }

    /// <summary>Stops with nothing queued, as the engine does before raising PlaybackEnded.</summary>
    public void SimulateEnd()
    {
        DropNext();
        State = PlayerState.Stopped;
    }

    public void Dispose()
    {
        _openGate.Set();
        _openGate.Dispose();
    }

    private void DropNext()
    {
        QueuedNext?.Dispose();
        QueuedNext = null;
        NextCommitted = false;
    }
}
