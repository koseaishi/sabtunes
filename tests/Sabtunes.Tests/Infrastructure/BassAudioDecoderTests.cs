using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Infrastructure.Audio;

namespace Sabtunes.Tests.Infrastructure;

[Collection(BassTests.Name)]
public sealed class BassAudioDecoderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly BassRuntime _runtime = new(NullLogger<BassRuntime>.Instance);
    private readonly BassAudioDecoder _decoder;

    public BassAudioDecoderTests() => _decoder = new BassAudioDecoder(_runtime, NullLogger<BassAudioDecoder>.Instance);

    public void Dispose()
    {
        _runtime.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public void MonoFile_IsReadToTheEnd_AsStereo()
    {
        using var audio = _decoder.TryOpen(SilentAudio.WriteWav(_directory.Path, "a.wav", seconds: 2));

        Assert.NotNull(audio);
        Assert.Equal(44100, audio.SampleRate);
        Assert.Equal(2, audio.Length.TotalSeconds, 0.01);

        var buffer = new float[10000];
        var total = 0;
        int count;
        while ((count = audio.Read(buffer)) > 0)
        {
            total += count;
        }

        Assert.Equal(2 * 44100 * 2, total);
    }

    [Fact]
    public void MissingFile_CannotBeOpened() => Assert.Null(_decoder.TryOpen(Path.Join(_directory.Path, "missing.wav")));
}
