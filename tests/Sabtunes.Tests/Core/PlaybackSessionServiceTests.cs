using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class PlaybackSessionServiceTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly InMemoryLibraryRepository _repository = new();
    private readonly PlaybackService _playback;
    private readonly PlaybackSessionService _session;

    public PlaybackSessionServiceTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _session = new PlaybackSessionService(_playback, _repository);
        _repository.UpsertTracks(TestTracks.Many("a.flac", "b.flac", "c.flac"));
    }

    public void Dispose()
    {
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public void Capture_EmptyQueue_ReturnsNull() => Assert.Null(_session.Capture());

    [Fact]
    public async Task RestoreAsync_FileGone_KeepsTheCurrentTrackAndPosition()
    {
        await _session.RestoreAsync(new PlaybackSession(["a.flac", "gone.flac", "c.flac"], CurrentIndex: 2, PositionSeconds: 42));

        Assert.Equal(["a.flac", "c.flac"], _playback.Queue.Select(item => item.Track.Path));
        Assert.Equal("c.flac", _playback.CurrentTrack?.Path);
        Assert.Equal(TimeSpan.FromSeconds(42), _playback.Position);
    }

    [Fact]
    public async Task RestoreAsync_TracksPassedOver_AreStillPassedOver()
    {
        var saved = new PlaybackSession(["gone.flac", "a.flac", "b.flac", "c.flac"], CurrentIndex: 3, PositionSeconds: 0) { PassedOver = [0, 1] };

        await _session.RestoreAsync(saved);

        Assert.Equal([true, false, false], _playback.Queue.Select(item => item.IsPassedOver));
        Assert.Equal([0], _session.Capture()!.PassedOver);
    }

    [Fact]
    public async Task RestoreAsync_ShuffledQueue_CanStillBeUnshuffled()
    {
        var saved = new PlaybackSession(["c.flac", "gone.flac", "a.flac", "b.flac"], CurrentIndex: 0, PositionSeconds: 0) { OriginalOrder = [2, 3, 1, 0] };
        await _playback.ShuffleAsync();
        await _session.RestoreAsync(saved);
        Assert.Equal([1, 2, 0], _session.Capture()!.OriginalOrder);

        await _playback.UnshuffleAsync();

        Assert.Equal(["a.flac", "b.flac", "c.flac"], _playback.Queue.Select(item => item.Track.Path));
        Assert.Equal("c.flac", _playback.CurrentTrack?.Path);
    }

    [Fact]
    public async Task RefreshTracksAsync_TagsEdited_UpdatesTheQueueWithoutChangingTheTrack()
    {
        await _playback.PlayAsync(TestTracks.Many("a.flac", "b.flac"), 0);
        var item = _playback.CurrentItem;
        var changes = new List<string>();
        _playback.CurrentTrackChanged += (_, _) => changes.Add("track");
        _playback.TrackDetailsChanged += (_, _) => changes.Add("details");
        _repository.UpsertTracks([TestTracks.Create("a.flac") with { Title = "Corrected" }]);

        await _session.RefreshTracksAsync();
        await _session.RefreshTracksAsync();

        Assert.Same(item, _playback.CurrentItem);
        Assert.Equal("Corrected", _playback.CurrentTrack?.Title);
        Assert.Equal(["details"], changes);
        Assert.Single(_engine.Played);
    }

    [Fact]
    public async Task Capture_AfterRestore_GivesTheSameSession()
    {
        await _session.RestoreAsync(new PlaybackSession(["b.flac", "a.flac"], CurrentIndex: 1, PositionSeconds: 5));

        var captured = _session.Capture();

        Assert.NotNull(captured);
        Assert.Equal(["b.flac", "a.flac"], captured.QueuePaths);
        Assert.Equal((1, 5d), (captured.CurrentIndex, captured.PositionSeconds));
    }
}
