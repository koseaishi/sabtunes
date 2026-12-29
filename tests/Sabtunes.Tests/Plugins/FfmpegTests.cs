using System.Buffers.Binary;
using System.Text;
using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Plugins.Converter;

namespace Sabtunes.Tests.Plugins;

/// <summary>Real conversions of a short 24-bit song.</summary>
public sealed class FfmpegTests : IDisposable
{
    private const int SampleRate = 96_000;
    private const int SampleSize = 3;
    private const string Title = "夏 & \"Song\"";

    private readonly TemporaryDirectory _directory = new();
    private readonly IFfmpeg _ffmpeg = new FfmpegLocator().Find(chosenPath: null)!;

    public void Dispose() => _directory.Dispose();

    [FfmpegFact]
    public async Task Convert_HighResolutionFlac_BecomesNormalFlacWithTagsAndCover()
    {
        var source = await CreateFlacAsync(seconds: 1);
        Assert.Equal(24, (await _ffmpeg.ReadFactsAsync(source, CancellationToken.None)).BitDepth);

        Assert.Equal(ConversionOutcome.Converted, await ConvertAsync(source, "flac-16"));

        await AssertSongAsync("song.flac", new SongFacts { Codec = "flac", SampleRate = 48_000, BitDepth = 16, HasCover = true });
    }

    [FfmpegFact]
    public async Task Convert_Mp3AndAac_KeepTagsAndCover()
    {
        var source = await CreateFlacAsync(seconds: 1);

        await ConvertAsync(source, "mp3-320");
        await ConvertAsync(source, "aac-256");

        await AssertSongAsync("song.mp3", new SongFacts { Codec = "mp3", SampleRate = 48_000, HasCover = true });
        await AssertSongAsync("song.m4a", new SongFacts { Codec = "aac", SampleRate = 48_000, HasCover = true });
    }

    [FfmpegFact]
    public async Task ReadFacts_NotMusic_IsRefused()
    {
        var path = Path.Join(_directory.Path, "text.mp3");
        await File.WriteAllTextAsync(path, "This is not music.");

        await Assert.ThrowsAsync<ConversionException>(() => _ffmpeg.ReadFactsAsync(path, CancellationToken.None));
    }

    [FfmpegFact]
    public async Task Encode_Stopped_EndsTheProgramAtOnce()
    {
        var source = await CreateFlacAsync(seconds: 120);
        using var stopping = new CancellationTokenSource();
        var destination = Path.Join(_directory.Path, "stopped.mp3");
        var facts = new SongFacts { Codec = "flac", SampleRate = SampleRate, BitDepth = 24 };
        var encoding = _ffmpeg.EncodeAsync(new EncodeRequest(source, destination, TargetFormat.All[0], facts), stopping.Token);
        while (!File.Exists(destination))
        {
            await Task.Delay(1);
        }

        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => encoding);

        // Nothing holds the file any more.
        File.Delete(destination);
        Assert.False(File.Exists(destination));
    }

    private async Task<string> CreateFlacAsync(int seconds)
    {
        var wave = Path.Join(_directory.Path, "source.wav");
        await File.WriteAllBytesAsync(wave, CreateWave(seconds));
        var flac = Path.Join(_directory.Path, "source.flac");
        var facts = await _ffmpeg.ReadFactsAsync(wave, CancellationToken.None);
        Assert.Equal(new SongFacts { Codec = "pcm_s24le", SampleRate = SampleRate, BitDepth = 24 }, facts);

        var highResolution = TargetFormat.All[0] with { Muxer = "flac", EncoderArguments = ["-c:a", "flac", "-sample_fmt", "s32", "-ar", "96000"] };
        await _ffmpeg.EncodeAsync(new EncodeRequest(wave, flac, highResolution, facts), CancellationToken.None);
        using var file = TagLib.File.Create(flac);
        file.Tag.Title = Title;
        file.Tag.Pictures = [new TagLib.Picture(new TagLib.ByteVector(TestImages.CreatePng(Colors.Red)))];
        file.Save();
        return flac;
    }

    private Task<ConversionOutcome> ConvertAsync(string source, string format) => new SongConverter(_ffmpeg, NullLogger.Instance).ConvertAsync(
        new SongToConvert(source, "song"),
        new ConversionJob(TargetFormat.All.Single(item => item.Id == format), Path.Join(_directory.Path, "out")),
        _ => { },
        CancellationToken.None);

    private async Task AssertSongAsync(string name, SongFacts expected)
    {
        var path = Path.Join(_directory.Path, "out", name);
        Assert.Equal(expected, await _ffmpeg.ReadFactsAsync(path, CancellationToken.None));
        using var file = TagLib.File.Create(path);
        Assert.Equal(Title, file.Tag.Title);
        Assert.Single(file.Tag.Pictures);
    }

    // A quiet tone, mono.
    private static byte[] CreateWave(int seconds)
    {
        const int HeaderSize = 44;
        var size = seconds * SampleRate * SampleSize;
        var wave = new byte[HeaderSize + size];
        var header = wave.AsSpan();
        Encoding.ASCII.GetBytes("RIFF").CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], HeaderSize - 8 + size);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[22..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], SampleRate * SampleSize);
        BinaryPrimitives.WriteInt16LittleEndian(header[32..], SampleSize);
        BinaryPrimitives.WriteInt16LittleEndian(header[34..], SampleSize * 8);
        Encoding.ASCII.GetBytes("data").CopyTo(header[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..], size);
        for (var index = 0; index < size / SampleSize; index++)
        {
            var sample = (int)(Math.Sin(index * 2 * Math.PI * 440 / SampleRate) * 1_000_000);
            var place = header[(HeaderSize + (index * SampleSize))..];
            place[0] = (byte)sample;
            place[1] = (byte)(sample >> 8);
            place[2] = (byte)(sample >> 16);
        }

        return wave;
    }
}
