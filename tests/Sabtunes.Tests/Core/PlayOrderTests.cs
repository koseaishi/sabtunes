using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

/// <summary>Repeat and shuffle, through the playback service.</summary>
public sealed class PlayOrderTests : IDisposable
{
    private static readonly string[] Album = ["a", "b", "c", "d", "e", "f"];

    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _service;

    public PlayOrderTests()
    {
        _service = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
    }

    private IEnumerable<string> QueuePaths => _service.Queue.Select(item => item.Track.Path);

    public void Dispose()
    {
        _service.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task RepeatAll_LastTrack_QueuesTheFirstOne()
    {
        await _service.SetRepeatAsync(RepeatMode.All);
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 2);

        Assert.Equal("a", _engine.QueuedNext?.Path);
        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        Assert.Equal("a", _service.CurrentTrack?.Path);
        Assert.Equal("b", _engine.QueuedNext?.Path);
        Assert.DoesNotContain(_service.Queue, item => item.IsPassedOver);
    }

    [Fact]
    public async Task RepeatOne_QueuesTheSameTrack_AndNextStillSkips()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _service.SetRepeatAsync(RepeatMode.One);
        Assert.Equal("a", _engine.QueuedNext?.Path);
        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());
        Assert.Equal("a", _service.CurrentTrack?.Path);
        Assert.Equal("a", _engine.QueuedNext?.Path);

        await _service.NextAsync();
        Assert.Equal("b", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task RepeatOff_AfterRepeatOne_QueuesTheFollowingTrack()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        await _service.SetRepeatAsync(RepeatMode.One);

        await _service.SetRepeatAsync(RepeatMode.Off);

        Assert.Equal("b", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task RepeatAll_NothingPlayable_GivesUp()
    {
        _engine.UnplayablePaths.UnionWith(["a", "b"]);
        await _service.SetRepeatAsync(RepeatMode.All);

        await _service.PlayAsync(TestTracks.Many("a", "b"), 1);

        Assert.Equal(PlayerState.Stopped, _service.State);
        Assert.Equal(2, _engine.OpenCount);
    }

    [Fact]
    public async Task RepeatAll_ClearPlayed_TakesBackTheRemovedNextTrack()
    {
        await _service.SetRepeatAsync(RepeatMode.All);
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        await _service.HandleTrackAdvancedAsync(_engine.SimulateAdvance());

        await _service.ClearPlayedAsync();

        Assert.Equal(["b"], QueuePaths);
        Assert.Equal("b", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task RepeatOne_ClearOnlyTrack_KeepsItPreparedToRepeat()
    {
        await _service.SetRepeatAsync(RepeatMode.One);
        await _service.PlayAsync(TestTracks.Many("a"), 0);

        await _service.ClearAsync();

        Assert.Equal("a", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task Shuffle_WhileAJumpIsOpening_IncludesTheTracksJumpedOver()
    {
        await _service.PlayAsync(TestTracks.Many(Album), 0);
        _engine.SlowPaths.Add("d");
        var jump = _service.PlayItemAsync(_service.Queue[3]);

        await _service.ShuffleAsync();
        _engine.ReleaseOpens();
        await jump;

        Assert.Equal(["a", "d"], QueuePaths.Take(2));
        Assert.DoesNotContain(_service.Queue, item => item.IsPassedOver);
    }

    [Fact]
    public async Task ClearPlayed_WhileAJumpIsOpening_KeepsTheTracksJumpedOver()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c", "d"), 0);
        await _service.NextAsync();
        _engine.SlowPaths.Add("d");
        var jump = _service.PlayItemAsync(_service.Queue[3]);

        await _service.ClearPlayedAsync();
        _engine.ReleaseOpens();
        await jump;

        Assert.Equal(["b", "c", "d"], QueuePaths);
    }

    [Fact]
    public async Task Shuffle_KeepsPlayedAndCurrent_AndMixesTheRest()
    {
        await _service.PlayAsync(TestTracks.Many(Album), 0);
        await _service.NextAsync();

        await _service.ShuffleAsync();

        Assert.Equal(["a", "b"], QueuePaths.Take(2));
        Assert.Equal(["c", "d", "e", "f"], QueuePaths.Skip(2).Order());
        Assert.Equal(QueuePaths.ElementAt(2), _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task Shuffle_StartedInTheMiddle_IncludesTheTracksPassedOver()
    {
        await _service.PlayAsync(TestTracks.Many(Album), 3);

        await _service.ShuffleAsync();

        Assert.Equal("d", QueuePaths.First());
        Assert.Equal(Album, QueuePaths.Order());
        Assert.DoesNotContain(_service.Queue, item => item.IsPassedOver);
    }

    [Fact]
    public async Task Shuffle_EngineAlreadyPlayingIntoNext_KeepsThatTrackNext()
    {
        await _service.PlayAsync(TestTracks.Many(Album), 0);
        _engine.NextCommitted = true;

        await _service.ShuffleAsync();

        Assert.Equal(["a", "b"], QueuePaths.Take(2));
    }

    [Fact]
    public async Task Unshuffle_RestoresTheOrder_AndGoesOnFromTheCurrentTrack()
    {
        await _service.PlayAsync(TestTracks.Many(Album), 3);
        await _service.ShuffleAsync();

        await _service.UnshuffleAsync();

        Assert.Equal(Album, QueuePaths);
        Assert.Equal([true, true, true, false, false, false], _service.Queue.Select(item => item.IsPassedOver));
        Assert.Equal("e", _engine.QueuedNext?.Path);
    }

    [Fact]
    public async Task Unshuffle_QueueChangedMeanwhile_KeepsAddedAndDropsRemoved()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        await _service.ShuffleAsync();
        await _service.PlayNextAsync(TestTracks.Many("x"));
        await _service.RemoveAsync(_service.Queue.Single(item => item.Track.Path == "b"));

        await _service.UnshuffleAsync();

        Assert.Equal(["a", "x", "c"], QueuePaths);
    }

    [Fact]
    public async Task PlayAsync_WhileShuffled_StartsWithTheChosenTrack()
    {
        await _service.ShuffleAsync();

        await _service.PlayAsync(TestTracks.Many(Album), 4);

        Assert.Equal("e", _service.CurrentTrack?.Path);
        Assert.Equal("e", QueuePaths.First());
        Assert.Equal(Album, QueuePaths.Order());
    }
}
