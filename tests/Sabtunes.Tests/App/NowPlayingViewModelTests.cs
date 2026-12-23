using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class NowPlayingViewModelTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _playback;
    private readonly NowPlayingViewModel _nowPlaying;

    public NowPlayingViewModelTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _nowPlaying = new NowPlayingViewModel(_playback, new NoProperties(), NullLogger<NowPlayingViewModel>.Instance);
    }

    public void Dispose()
    {
        _nowPlaying.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task IsFullCoverShown_NextTrackOfTheSameAlbum_StaysOn()
    {
        await _playback.PlayAsync([TestTracks.Create("a.flac")], 0);
        _nowPlaying.IsFullCoverShown = true;

        await _playback.PlayAsync([TestTracks.Create("b.flac") with { Album = "ALBUM" }], 0);

        Assert.True(_nowPlaying.IsFullCoverShown);
    }

    [Fact]
    public async Task IsFullCoverShown_AnotherAlbum_GoesBackToTheSquare()
    {
        await _playback.PlayAsync([TestTracks.Create("a.flac")], 0);
        _nowPlaying.IsFullCoverShown = true;

        await _playback.PlayAsync([TestTracks.Create("b.flac") with { Album = "Another album" }], 0);

        Assert.False(_nowPlaying.IsFullCoverShown);
    }

    private sealed class NoProperties : IAudioPropertiesReader
    {
        public AudioProperties? TryRead(string path) => null;
    }
}
