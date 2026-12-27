using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Tests.Fakes;
using static Sabtunes.Tests.Fakes.FakeAudioDecoder;

namespace Sabtunes.Tests.Core.Sound;

public sealed class UpcomingSoundServiceTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly FakeAudioDecoder _decoder = new();
    private readonly FakeSoundGraphStore _store = new();
    private readonly PlaybackService _playback;
    private readonly UpcomingSoundService _upcoming;

    public UpcomingSoundServiceTests()
    {
        foreach (var path in new[] { "a", "b", "c" })
        {
            _decoder.Songs[path] = FakeSong.Tone(0.1, 440);
        }

        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        var analysis = new SoundAnalysisService(_decoder, _store, NullLogger<SoundAnalysisService>.Instance);
        _upcoming = new UpcomingSoundService(_playback, analysis, NullLogger<UpcomingSoundService>.Instance);
    }

    public void Dispose()
    {
        _upcoming.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task SongStarts_OnlyTheNextOneIsMeasured()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        Assert.Equal(0, _decoder.OpenCount);

        await WaitForAsync("b");
        Assert.False(_store.Contains("a"));
        Assert.False(_store.Contains("c"));
    }

    [Fact]
    public async Task SkippedOnRightAway_TheOneSkippedPastIsNotMeasured()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        await _playback.NextAsync();

        await WaitForAsync("c");
        Assert.False(_store.Contains("b"));
    }

    private async Task WaitForAsync(string path)
    {
        for (var attempt = 0; attempt < 1000 && !_store.Contains(path); attempt++)
        {
            await Task.Delay(10);
        }

        Assert.True(_store.Contains(path));
    }
}
