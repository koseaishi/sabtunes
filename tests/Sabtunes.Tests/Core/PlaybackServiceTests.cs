using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class PlaybackServiceTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _service;

    public PlaybackServiceTests()
    {
        _service = new PlaybackService(
            _engine,
            Options.Create(new PlaybackOptions()),
            NullLogger<PlaybackService>.Instance);
    }

    public void Dispose()
    {
        _service.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task PlayAsync_StartsTrackAndQueuesTheFollowingOne()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);

        Assert.Equal(["a"], _engine.Played.Select(track => track.Path));
        Assert.Equal("b", _engine.QueuedNext?.Path);
        Assert.Equal("a", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task PlayAsync_UnplayableTracks_AreSkipped()
    {
        _engine.UnplayablePaths.Add("a");
        _engine.UnplayablePaths.Add("c");

        await _service.PlayAsync(TestTracks.Many("a", "b", "c", "d"), 0);

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal("d", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task PlayAsync_NothingPlayable_Stops()
    {
        _engine.UnplayablePaths.Add("a");

        await _service.PlayAsync(TestTracks.Many("a"), 0);

        Assert.Empty(_engine.Played);
        Assert.Null(_service.CurrentTrack);
        Assert.Equal(PlayerState.Stopped, _service.State);
    }

    [Fact]
    public async Task TrackAdvanced_MovesToQueuedTrackAndQueuesTheNextOne()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);

        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal("c", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task TrackAdvanced_LastTrack_QueuesNothing()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Null(_engine.QueuedNext);
    }

    [Fact]
    public async Task TrackAdvanced_ForTrackTheServiceDidNotQueue_KeepsCurrent()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);

        using var stranger = new FakeAudioTrack("stranger", 0);
        await _service.HandleTrackAdvancedAsync(stranger);

        Assert.Equal("a", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task PlayNextAsync_InsertsAfterCurrentAndQueuesIt()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _service.PlayNextAsync(TestTracks.Many("x"));

        Assert.Equal(["a", "x", "b"], QueuePaths());
        Assert.Equal("x", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task PlayNextAsync_WhileHandoffAlreadyStarted_LabelsTheTrackThatIsHeard()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        _engine.NextCommitted = true;

        await _service.PlayNextAsync(TestTracks.Many("x"));
        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Equal("b", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task PlayNextAsync_WhileHandoffAlreadyStarted_InsertsAfterTheStartingTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        _engine.NextCommitted = true;

        await _service.PlayNextAsync(TestTracks.Many("x"));
        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Equal(["a", "b", "x", "c"], QueuePaths());
        Assert.Equal("x", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task PlayNextAsync_AfterPlaybackEnded_PlaysTheInsertedTracks()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);
        _engine.SimulateEnd();
        await _service.HandlePlaybackEndedAsync();

        await _service.PlayNextAsync(TestTracks.Many("x"));

        Assert.Equal("x", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task RemoveAsync_NextTrackAlreadyStarting_IsKept()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        _engine.NextCommitted = true;

        await _service.RemoveAsync(_service.Queue[1]);
        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Equal(["a", "b", "c"], QueuePaths());
        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal("c", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task ClearAsync_NextTrackAlreadyStarting_KeepsIt()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        _engine.NextCommitted = true;

        await _service.ClearAsync();

        Assert.Equal(["a", "b"], QueuePaths());
    }

    [Fact]
    public async Task EnqueueAsync_KeepsTheAlreadyQueuedNextTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        var queued = _engine.QueuedNext;

        await _service.EnqueueAsync(TestTracks.Many("c"));

        Assert.Equal(["a", "b", "c"], QueuePaths());
        Assert.Same(queued, _engine.QueuedNext);
    }

    [Fact]
    public async Task EnqueueAsync_OnLastTrack_QueuesTheNewTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);

        await _service.EnqueueAsync(TestTracks.Many("b"));

        Assert.Equal("b", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task EnqueueAsync_NothingPlaying_StartsPlaying()
    {
        await _service.EnqueueAsync(TestTracks.Many("a"));

        Assert.Equal("a", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task EnqueueAsync_AfterPlaybackEnded_PlaysTheNewTracks()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);
        _engine.SimulateEnd();
        await _service.HandlePlaybackEndedAsync();

        await _service.EnqueueAsync(TestTracks.Many("b"));

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal(PlayerState.Playing, _service.State);
    }

    [Fact]
    public async Task EnqueueAsync_WhileStartIsOpening_AppendsToTheNewQueue()
    {
        _engine.SlowPaths.Add("a");
        var start = _service.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _service.EnqueueAsync(TestTracks.Many("x"));
        _engine.ReleaseOpens();
        await start;

        Assert.Equal(["a", "b", "x"], QueuePaths());
        Assert.Equal("a", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task PlayNextAsync_WhileSkipIsOpening_InsertsAfterTheTrackBeingStarted()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        _engine.SlowPaths.Add("b");
        var next = _service.NextAsync();

        await _service.PlayNextAsync(TestTracks.Many("x"));
        _engine.ReleaseOpens();
        await next;

        Assert.Equal(["a", "b", "x", "c"], QueuePaths());
        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal("x", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task PlaybackEnded_WhileFollowingTrackStillOpening_StartsIt()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);
        _engine.SlowPaths.Add("b");
        var enqueue = _service.EnqueueAsync(TestTracks.Many("b"));

        // "b" is still opening when "a" runs out.
        _engine.SimulateEnd();
        var ended = _service.HandlePlaybackEndedAsync();
        _engine.ReleaseOpens();
        await enqueue;
        await ended;

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal(["a", "b"], _engine.Played.Select(track => track.Path));
    }

    [Fact]
    public async Task RemoveAsync_QueuedNextTrack_QueuesTheOneAfter()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);

        await _service.RemoveAsync(_service.Queue[1]);

        Assert.Equal(["a", "c"], QueuePaths());
        Assert.Equal("c", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task RemoveAsync_PlayingTrack_IsIgnored()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _service.RemoveAsync(_service.Queue[0]);

        Assert.Equal(["a", "b"], QueuePaths());
    }

    [Fact]
    public async Task ClearAsync_KeepsOnlyThePlayingTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 1);

        await _service.ClearAsync();

        Assert.Equal(["b"], QueuePaths());
        Assert.Null(_engine.QueuedNext);
    }

    [Fact]
    public async Task SameTrackQueuedTwice_EntriesStayDistinct()
    {
        var track = TestTracks.Create("a");
        await _service.PlayAsync([track, track], 0);

        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Same(_service.Queue[1], _service.CurrentItem);
    }

    [Fact]
    public async Task PreviousAsync_PastThreshold_RestartsCurrentTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 1);
        _engine.Position = TimeSpan.FromSeconds(10);

        await _service.PreviousAsync();

        Assert.Equal(TimeSpan.Zero, _engine.LastSeek);
        Assert.Equal("b", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task PreviousAsync_NearStart_PlaysPreviousTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 1);
        _engine.Position = TimeSpan.FromSeconds(1);

        await _service.PreviousAsync();

        Assert.Equal("a", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task NextAsync_OnLastTrack_DoesNothing()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);

        await _service.NextAsync();

        Assert.Single(_engine.Played);
    }

    [Fact]
    public async Task TogglePauseAsync_PausesResumesAndRestartsAfterEnd()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);

        await _service.TogglePauseAsync();
        Assert.Equal(PlayerState.Paused, _service.State);

        await _service.TogglePauseAsync();
        Assert.Equal(PlayerState.Playing, _service.State);

        _engine.SimulateEnd();
        await _service.HandlePlaybackEndedAsync();
        await _service.TogglePauseAsync();
        Assert.Equal(2, _engine.Played.Count);
    }

    [Fact]
    public async Task PlayAsync_AlbumMode_OpensWithAlbumGain()
    {
        await _service.PlayAsync([TestTracks.Create("a", trackGainDb: -3, albumGainDb: -6)], 0);

        Assert.Equal(-6, _engine.Played[0].GainDb);
    }

    private IEnumerable<string> QueuePaths() => _service.Queue.Select(item => item.Track.Path);

    [Fact]
    public void Restore_ShowsTheTrackWithoutPlaying()
    {
        _service.Restore(TestTracks.Many("a", "b", "c"), 1, TimeSpan.FromSeconds(42));

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal(3, _service.Queue.Count);
        Assert.Empty(_engine.Played);
        Assert.Equal(PlayerState.Stopped, _service.State);
        Assert.Equal(TimeSpan.FromSeconds(42), _service.Position);
        Assert.Equal(TimeSpan.FromMinutes(3), _service.Duration);
    }

    [Fact]
    public async Task Restore_ThenPlay_StartsWhereItStopped()
    {
        _service.Restore(TestTracks.Many("a", "b"), 0, TimeSpan.FromSeconds(42));

        await _service.TogglePauseAsync();

        Assert.Equal(["a"], _engine.Played.Select(track => track.Path));
        Assert.Equal(TimeSpan.FromSeconds(42), _engine.LastStartAt);
    }

    [Fact]
    public async Task Restore_SeekBeforePlaying_MovesTheResumePoint()
    {
        _service.Restore(TestTracks.Many("a"), 0, TimeSpan.FromSeconds(42));

        _service.Seek(TimeSpan.FromSeconds(90));
        await _service.TogglePauseAsync();

        Assert.Equal(TimeSpan.FromSeconds(90), _engine.LastStartAt);
    }

    [Fact]
    public async Task Restore_PlayingAnotherTrack_StartsItFromTheBeginning()
    {
        _service.Restore(TestTracks.Many("a", "b"), 0, TimeSpan.FromSeconds(42));

        await _service.PlayItemAsync(_service.Queue[1]);
        Assert.Equal(TimeSpan.Zero, _engine.LastStartAt);

        // The saved point is used up: going back to the first track starts it from the top too.
        await _service.PlayItemAsync(_service.Queue[0]);
        Assert.Equal(TimeSpan.Zero, _engine.LastStartAt);
    }

    [Fact]
    public async Task Restore_AfterTheQueueWasUsed_DoesNothing()
    {
        await _service.PlayAsync(TestTracks.Many("x"), 0);

        _service.Restore(TestTracks.Many("a", "b"), 0, TimeSpan.FromSeconds(42));

        Assert.Equal("x", _service.CurrentTrack?.Path);
        Assert.Single(_service.Queue);
    }

    [Fact]
    public void Restore_PositionPastTheEnd_StartsFromTheTop()
    {
        _service.Restore(TestTracks.Many("a"), 0, TimeSpan.FromMinutes(10));

        Assert.Equal(TimeSpan.Zero, _service.Position);
    }
}
