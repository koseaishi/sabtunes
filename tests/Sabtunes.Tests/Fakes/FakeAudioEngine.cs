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

    public bool Play(IAudioTrack track, TimeSpan startAt)
    {
        DropNext();
        LastStartAt = startAt;
        Played.Add((FakeAudioTrack)track);
        State = PlayerState.Playing;
        return true;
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
