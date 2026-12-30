using Sabtunes.Plugins.NowPlaying;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Plugins;

public sealed class TunaTrackTests
{
    private readonly FakePluginPlayer _player = new();

    [Fact]
    public void From_Playing_DescribesTheSong()
    {
        _player.SetTrack("Title");
        _player.IsPlaying = true;
        _player.Position = TimeSpan.FromSeconds(1.5);

        var track = TunaTrack.From(_player);

        Assert.Equal("playing", track.Status);
        Assert.Equal("Title", track.Title);
        Assert.Equal(["Artist"], track.Artists);
        Assert.Equal("Album", track.Album);
        Assert.Equal(1500, track.Progress);
        Assert.Equal(180_000, track.Duration);
    }

    [Fact]
    public void From_JustStarted_IsPlaying()
    {
        _player.SetTrack("Title");
        _player.IsPlaying = true;

        Assert.Equal("playing", TunaTrack.From(_player).Status);
    }

    [Fact]
    public void From_Paused_KeepsTheSong()
    {
        _player.SetTrack("Title");
        _player.Position = TimeSpan.FromSeconds(30);

        var track = TunaTrack.From(_player);

        Assert.Equal("paused", track.Status);
        Assert.Equal("Title", track.Title);
    }

    [Fact]
    public void From_PausedAtTheStart_KeepsTheSong()
    {
        _player.SetTrack("Title");

        var track = TunaTrack.From(_player);

        Assert.Equal("paused", track.Status);
        Assert.Equal("Title", track.Title);
    }

    [Fact]
    public void From_NothingPlayed_IsStopped() => Assert.Equal("stopped", TunaTrack.From(_player).Status);
}
