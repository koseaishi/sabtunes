using Sabtunes.Plugins.Converter;

namespace Sabtunes.Tests.Plugins;

public sealed class TargetFormatTests
{
    [Theory]
    [InlineData("flac-16", "flac", 44_100, 16, true)]
    [InlineData("flac-16", "flac", 48_000, 24, false)]
    [InlineData("flac-16", "flac", 96_000, 16, false)]
    [InlineData("flac-16", "flac", 44_100, 0, false)]
    [InlineData("flac-16", "alac", 44_100, 16, false)]
    [InlineData("flac-16", "pcm_s16le", 44_100, 16, false)]
    [InlineData("flac-16", "dsd_lsbf_planar", 352_800, 8, false)]
    [InlineData("flac-16", "dst", 352_800, 0, false)]
    [InlineData("flac-16", "mp3", 44_100, 0, true)]
    [InlineData("flac-16", "opus", 48_000, 0, true)]
    [InlineData("mp3-320", "mp3", 44_100, 0, true)]
    [InlineData("mp3-320", "aac", 44_100, 0, false)]
    [InlineData("mp3-320", "flac", 44_100, 16, false)]
    [InlineData("aac-256", "aac", 44_100, 0, true)]
    public void IsFineAsItIs_OnlyWhereConvertingGainsNothing(string id, string codec, int sampleRate, int bitDepth, bool expected)
    {
        var format = TargetFormat.All.Single(format => format.Id == id);
        var song = new SongFacts { Codec = codec, SampleRate = sampleRate, BitDepth = bitDepth };

        Assert.Equal(expected, format.IsFineAsItIs(song, "song" + format.Extension));
        Assert.False(format.IsFineAsItIs(song with { HasVideo = true }, "song" + format.Extension));
    }

    [Theory]
    [InlineData("song.MP3", true)]
    [InlineData("song.mka", false)]
    public void IsFineAsItIs_OnlyInAFileOfThatKind(string path, bool expected) =>
        Assert.Equal(expected, TargetFormat.All[0].IsFineAsItIs(new SongFacts { Codec = "mp3", SampleRate = 44_100 }, path));

    [Fact]
    public void TryRead_SongWithCover_KnowsWhatItIs()
    {
        const string Answer = """
            { "streams": [
              { "codec_name": "mjpeg", "codec_type": "video", "bits_per_raw_sample": "8", "disposition": { "attached_pic": 1 } },
              { "codec_name": "flac", "codec_type": "audio", "sample_rate": "96000", "bits_per_sample": 0, "bits_per_raw_sample": "24", "disposition": { "attached_pic": 0 } } ] }
            """;

        Assert.Equal(new SongFacts { Codec = "flac", SampleRate = 96_000, BitDepth = 24, HasCover = true }, FfprobeAnswer.TryRead(Answer));
    }

    [Theory]
    [InlineData("""{ "streams": [ { "codec_name": "mjpeg", "codec_type": "video" } ] }""")]
    [InlineData("{ }")]
    [InlineData("")]
    public void TryRead_NoSound_GivesNothing(string answer) => Assert.Null(FfprobeAnswer.TryRead(answer));
}
