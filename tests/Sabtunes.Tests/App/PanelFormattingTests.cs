using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Tests.App;

public sealed class PanelFormattingTests
{
    [Fact]
    public void AlbumSummary_ListsYearCountLengthAndFormats()
    {
        var tracks = new[]
        {
            TestTracks.Create(@"C:\M\01.flac"),
            TestTracks.Create(@"C:\M\02.flac"),
            TestTracks.Create(@"C:\M\03.mp3"),
        };

        var summary = AlbumDetailsViewModel.Summarize(tracks);

        Assert.Equal("2020 · 3 tracks · 9:00 · FLAC/MP3", summary);
    }

    [Fact]
    public void Quality_LossyFile_SkipsBitDepth()
    {
        var properties = new AudioProperties
        {
            Codec = "MPEG Version 1 Audio, Layer 3",
            BitrateKbps = 320,
            SampleRateHz = 44100,
            BitsPerSample = 0,
            Channels = 2,
        };

        var quality = NowPlayingViewModel.FormatQuality(@"C:\M\a.mp3", properties);

        Assert.Equal("MP3 · 44.1 kHz · 320 kbps", quality);
    }

    [Fact]
    public void Quality_HiResFile_ShowsEverything()
    {
        var properties = new AudioProperties
        {
            Codec = "Flac Audio",
            BitrateKbps = 2116,
            SampleRateHz = 96000,
            BitsPerSample = 24,
            Channels = 2,
        };

        var quality = NowPlayingViewModel.FormatQuality(@"C:\M\a.flac", properties);

        Assert.Equal("FLAC · 24-bit · 96 kHz · 2,116 kbps", quality);
    }
}
