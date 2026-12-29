using Sabtunes.Plugins.Converter;

namespace Sabtunes.Tests.Plugins;

public sealed class EncodeArgumentsTests
{
    [Theory]
    [InlineData(96_000, 24, "aresample=osr=48000:osf=s16:dither_method=triangular")]
    [InlineData(88_200, 24, "aresample=osr=44100:osf=s16:dither_method=triangular")]
    [InlineData(44_100, 24, "aresample=osf=s16:dither_method=triangular")]
    [InlineData(96_000, 16, "aresample=osr=48000:osf=s16:dither_method=triangular")]
    [InlineData(44_100, 16, "aresample=osf=s16")]
    public void Create_Flac_BecomesNormalAndIsDitheredWhereRounded(int sampleRate, int bitDepth, string filter) =>
        Assert.Equal(filter, After(Create("flac-16", sampleRate, bitDepth), "-af"));

    [Theory]
    [InlineData(192_000, "aresample=osr=48000")]
    [InlineData(352_800, "aresample=osr=44100")]
    [InlineData(44_100, null)]
    public void Create_Mp3_OnlyLowersTheSampleRate(int sampleRate, string? filter) =>
        Assert.Equal(filter, After(Create("mp3-320", sampleRate, bitDepth: 24), "-af"));

    [Theory]
    [InlineData(@"C:\a.opus", 2)]
    [InlineData(@"C:\a.OGG", 2)]
    [InlineData(@"C:\a.flac", 1)]
    public void Create_Ogg_TakesTheTagsFromTheSoundToo(string source, int count)
    {
        var arguments = EncodeArguments.Create(new EncodeRequest(source, "b", Format("mp3-320"), Facts(44_100, 16)));

        Assert.Equal(count, arguments.Count(argument => argument == "-map_metadata"));
    }

    [Theory]
    [InlineData(CoverHandling.Keep, true, true)]
    [InlineData(CoverHandling.LeaveOut, true, false)]
    [InlineData(CoverHandling.Keep, false, false)]
    public void Create_Cover_ComesAlongWhenThereIsOne(object covers, bool hasCover, bool isTaken)
    {
        var facts = Facts(44_100, 16) with { HasCover = hasCover };

        var arguments = EncodeArguments.Create(new EncodeRequest("a", "b", Format("mp3-320"), facts, (CoverHandling)covers));

        Assert.Equal(isTaken, arguments.Contains("0:v?"));
    }

    [Fact]
    public void Format_ArgumentsWithSpecialCharacters_AreQuoted() => Assert.Equal(
        @"ffmpeg -map 0:a:0 ""C:\Rock & Roll\1.flac"" C:\a.mp3",
        CommandLine.Format("ffmpeg", ["-map", "0:a:0", @"C:\Rock & Roll\1.flac", @"C:\a.mp3"]));

    [Theory]
    [InlineData("a.flac", "a.flac")]
    [InlineData("夏\u3000空.flac", "\"夏\u3000空.flac\"")]
    [InlineData("Don\u2019t.flac", "\"Don\u2019t.flac\"")]
    [InlineData("Ke$ha.flac", "'Ke$ha.flac'")]
    [InlineData("It's $5.flac", "'It''s $5.flac'")]
    [InlineData("\u201CLow\u201D.flac", "'\u201CLow\u201D.flac'")]
    public void Format_FileNames_StayWholeInPowerShell(string name, string expected) =>
        Assert.Equal($"ffmpeg {expected}", CommandLine.Format("ffmpeg", [name]));

    private static IReadOnlyList<string> Create(string format, int sampleRate, int bitDepth) =>
        EncodeArguments.Create(new EncodeRequest("a", "b", Format(format), Facts(sampleRate, bitDepth)));

    private static TargetFormat Format(string id) => TargetFormat.All.Single(format => format.Id == id);

    private static SongFacts Facts(int sampleRate, int bitDepth) => new() { Codec = "flac", SampleRate = sampleRate, BitDepth = bitDepth };

    private static string? After(IReadOnlyList<string> arguments, string option) =>
        arguments.SkipWhile(argument => argument != option).Skip(1).FirstOrDefault();
}
