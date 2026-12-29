using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure.Tags;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// Reads real files. The format comes from what is in them, not from their names.
/// </summary>
public sealed class TagLibTagReaderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TagLibTagReader _reader = new();

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(16, AudioFormats.Flac16)]
    [InlineData(24, AudioFormats.Flac24)]
    public void Read_Flac_TellsTheBitDepth(int bits, AudioFormats expected) =>
        Assert.Equal(expected, _reader.Read(WriteFlac(bits)).Format);

    [Fact]
    public void Read_Mp3AndWav_TellsTheFormat()
    {
        Assert.Equal(AudioFormats.Mp3, _reader.Read(SilentAudio.WriteMp3(_directory.Path, "a.mp3", seconds: 1)).Format);
        Assert.Equal(AudioFormats.Wav, _reader.Read(SilentAudio.WriteWav(_directory.Path, "a.wav", seconds: 1)).Format);
    }

    [Fact]
    public void Read_M4a_TellsLosslessFromLossy()
    {
        var path = SilentAudio.WriteM4a(_directory.Path, "a.m4a");
        Assert.Equal(AudioFormats.Aac, _reader.Read(path).Format);

        // The same file, but named as Apple Lossless where its sound is described.
        var bytes = File.ReadAllBytes(path);
        "alac"u8.CopyTo(bytes.AsSpan(bytes.AsSpan().IndexOf("mp4a"u8)));
        File.WriteAllBytes(path, bytes);

        Assert.Equal(AudioFormats.Alac, _reader.Read(path).Format);
    }

    // Only the header, which holds one second of 44.1 kHz stereo.
    private string WriteFlac(int bits)
    {
        const int InfoLength = 34;
        const ulong SampleRate = 44100;
        const byte LastInfoBlock = 0x80;
        var path = Path.Join(_directory.Path, $"{bits}.flac");
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("fLaC"u8);
        writer.Write([LastInfoBlock, 0, 0, InfoLength]);
        var info = new byte[InfoLength];

        // 20 bits of sample rate, 3 of channels less one, 5 of bits less one, 36 of samples.
        var packed = (SampleRate << 44) | (1UL << 41) | ((ulong)(bits - 1) << 36) | SampleRate;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(info.AsSpan(10), packed);
        writer.Write(info);
        writer.Write(new byte[1000]);
        return path;
    }
}
