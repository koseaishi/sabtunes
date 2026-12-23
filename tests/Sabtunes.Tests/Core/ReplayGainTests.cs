using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Tests.Core;

public sealed class ReplayGainTests
{
    [Fact]
    public void GetGainDb_AlbumModeWithoutAlbumGain_FallsBackToTrackGain()
    {
        var track = TestTracks.Create("a", trackGainDb: -4);

        var gain = ReplayGain.GetGainDb(track, new PlaybackOptions { ReplayGainMode = ReplayGainMode.Album });

        Assert.Equal(-4, gain);
    }

    [Fact]
    public void GetGainDb_TrackMode_IgnoresAlbumGain()
    {
        var track = TestTracks.Create("a", trackGainDb: -4, albumGainDb: -7);

        var gain = ReplayGain.GetGainDb(track, new PlaybackOptions { ReplayGainMode = ReplayGainMode.Track });

        Assert.Equal(-4, gain);
    }

    [Fact]
    public void GetGainDb_Off_ReturnsZero()
    {
        var track = TestTracks.Create("a", trackGainDb: -4, albumGainDb: -7);

        var gain = ReplayGain.GetGainDb(track, new PlaybackOptions { ReplayGainMode = ReplayGainMode.Off, PreampDb = 3 });

        Assert.Equal(0, gain);
    }

    [Fact]
    public void GetGainDb_AddsPreampOnlyToTaggedTracks()
    {
        var options = new PlaybackOptions { PreampDb = 2 };

        Assert.Equal(-4, ReplayGain.GetGainDb(TestTracks.Create("a", trackGainDb: -6), options));
        Assert.Equal(0, ReplayGain.GetGainDb(TestTracks.Create("b"), options));
    }
}
