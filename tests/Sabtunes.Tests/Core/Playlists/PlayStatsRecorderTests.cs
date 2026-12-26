using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class PlayStatsRecorderTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _playback;
    private readonly InMemoryPlaylistRepository _store = new();
    private readonly PlayStatsRecorder _recorder;

    public PlayStatsRecorderTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _recorder = new PlayStatsRecorder(_playback, _store, TimeProvider.System, NullLogger<PlayStatsRecorder>.Instance);
    }

    public void Dispose()
    {
        _recorder.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task CountsEveryFinishedTrack()
    {
        var recorded = 0;
        _recorder.PlayRecorded += (_, _) => Interlocked.Increment(ref recorded);
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);
        await _playback.HandleTrackAdvancedAsync(_engine.SimulateAdvance());
        _engine.SimulateEnd();
        await _playback.HandlePlaybackEndedAsync();

        // Counts are stored in the background.
        for (var attempt = 0; attempt < 200 && Volatile.Read(ref recorded) < 2; attempt++)
        {
            await Task.Delay(10);
        }

        var stats = _store.GetPlayStats();
        Assert.Equal(1, stats["a"].PlayCount);
        Assert.Equal(1, stats["b"].PlayCount);
        Assert.Equal(2, recorded);
    }
}
