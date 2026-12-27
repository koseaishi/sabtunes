using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;
using static Sabtunes.Tests.Fakes.FakeAudioDecoder;

namespace Sabtunes.Tests.Core.Sound;

public sealed class SoundAnalysisServiceTests
{
    private const string Song = @"C:\M\1.flac";

    private readonly FakeAudioDecoder _decoder = new();
    private readonly FakeSoundGraphStore _store = new();
    private readonly SoundAnalysisService _analysis;

    public SoundAnalysisServiceTests() =>
        _analysis = new SoundAnalysisService(_decoder, _store, NullLogger<SoundAnalysisService>.Instance);

    [Fact]
    public async Task Waveform_OfALongSong_HasNoMoreSlicesThanAScreenCanShow()
    {
        var waveform = await MeasureWaveformAsync(FakeSong.Tone(60, 440, level: 0.5) with { SampleRate = 8000 });

        Assert.Equal(Waveform.MostSlices, waveform.SliceCount);
        Assert.All(waveform.Fold(SoundChannel.Peak, 10), level => Assert.Equal(0.5, level, 0.02));
    }

    [Fact]
    public async Task Waveform_FollowsTheLoudness_ForEachSide()
    {
        // The left side stops halfway, the right side is half as loud.
        var waveform = await MeasureWaveformAsync(new FakeSong(2, time =>
        {
            var sample = Math.Sin(2 * Math.PI * 440 * time);
            return (time < 1 ? sample : 0, sample / 2);
        }));

        var left = waveform.Fold(SoundChannel.Left, 2);
        var right = waveform.Fold(SoundChannel.Right, 2);
        Assert.Equal(1, left[0], 0.02);
        Assert.Equal(0, left[1], 0.02);
        Assert.Equal(0.5, right[0], 0.02);
        Assert.Equal(0.5, right[1], 0.02);
    }

    [Theory]
    [InlineData(50, SoundChannel.Bass)]
    [InlineData(700, SoundChannel.Middle)]
    [InlineData(9000, SoundChannel.Treble)]
    public async Task Waveform_PutsATone_MostlyInItsOwnLayer(double frequency, SoundChannel expected)
    {
        var waveform = await MeasureWaveformAsync(FakeSong.Tone(1, frequency));

        var layers = new[] { SoundChannel.Bass, SoundChannel.Middle, SoundChannel.Treble }
            .ToDictionary(layer => layer, layer => waveform.Fold(layer, 1)[0]);
        Assert.InRange(layers[expected], 0.6, 0.75);
        Assert.All(layers.Where(layer => layer.Key != expected), layer => Assert.True(layer.Value < layers[expected] / 5));
    }

    [Theory]
    [InlineData(55)]
    [InlineData(180)]
    [InlineData(440)]
    [InlineData(700)]
    [InlineData(2800)]
    [InlineData(10000)]
    public async Task Spectrum_ShowsATone_InTheRowOfItsPitch(double frequency)
    {
        var spectrum = await MeasureSpectrumAsync(FakeSong.Tone(4, frequency));

        var musical = MiddleColumn(spectrum.Musical.Overview, MusicalScale.RowCount);
        Assert.Equal(MusicalScale.ShareOf(frequency), ShareOfStrongest(musical), 1.5 / MusicalScale.RowCount);
        var technical = MiddleColumn(spectrum.Technical.Overview, AudioSpectrum.TechnicalRowCount);
        Assert.Equal(frequency / 22050, ShareOfStrongest(technical), 1.5 / AudioSpectrum.TechnicalRowCount);
        var closeTechnical = MiddleColumn(spectrum.Technical.Detail, AudioSpectrum.TechnicalRowCount);
        Assert.Equal(ShareOfStrongest(technical), ShareOfStrongest(closeTechnical));
    }

    [Fact]
    public async Task Spectrum_AToneThatStartsHalfway_ShowsFromTheMiddleOn()
    {
        var spectrum = await MeasureSpectrumAsync(new FakeSong(10, time =>
        {
            var sample = time < 5 ? 0 : Math.Sin(2 * Math.PI * 1000 * time);
            return (sample, sample);
        }));

        var row = (int)(MusicalScale.ShareOf(1000) * MusicalScale.RowCount);
        var strengths = Enumerable.Range(0, spectrum.Musical.Detail.Length / MusicalScale.RowCount)
            .Select(column => spectrum.Musical.Detail[(column * MusicalScale.RowCount) + row])
            .ToArray();
        var first = Array.FindIndex(strengths, strength => strength > 200);
        Assert.Equal(5, first / spectrum.ColumnsPerSecond, 0.1);
        Assert.All(strengths[(first + 5)..^5], strength => Assert.True(strength > 200));
    }

    [Fact]
    public async Task Spectrum_FileShorterThanItClaims_IsSilentWhereItEnds()
    {
        var spectrum = await MeasureSpectrumAsync(FakeSong.Tone(2, 440) with { ClaimedSeconds = 4 });

        var row = (int)(MusicalScale.ShareOf(440) * MusicalScale.RowCount);
        var columnCount = spectrum.Musical.Detail.Length / MusicalScale.RowCount;
        Assert.True(spectrum.Musical.Detail[(columnCount / 4 * MusicalScale.RowCount) + row] > 200);
        Assert.Equal(0, spectrum.Musical.Detail[(columnCount * 3 / 4 * MusicalScale.RowCount) + row]);
    }

    [Fact]
    public async Task Spectrum_OfALongSong_HasNoMoreColumnsThanAShortOne()
    {
        // A low sample rate keeps the test quick; only the length matters.
        var spectrum = await MeasureSpectrumAsync(new FakeSong(3600, _ => (0.5, 0.5)) { SampleRate = 1000 });

        Assert.InRange(spectrum.Musical.Detail.Length / MusicalScale.RowCount, 30000, 36000);
        Assert.InRange(spectrum.Musical.Overview.Length / MusicalScale.RowCount, 1500, 2000);
        Assert.Equal(3600, spectrum.Musical.Detail.Length / MusicalScale.RowCount / spectrum.ColumnsPerSecond, 1.0);
    }

    [Fact]
    public async Task UnreadableFile_GivesNothing()
    {
        Assert.Null(await _analysis.GetGraphAsync(@"C:\missing.flac", CancellationToken.None));
    }

    [Fact]
    public async Task EmptyFile_IsSilence()
    {
        var waveform = await MeasureWaveformAsync(new FakeSong(0, _ => (0, 0)));
        var spectrum = await MeasureSpectrumAsync(new FakeSong(0, _ => (0, 0)));

        Assert.Equal(0, waveform.Fold(SoundChannel.Loudness, 1)[0]);
        Assert.True(spectrum.Musical.Detail.IndexOfAnyExcept((byte)0) < 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(74)]
    [InlineData(77)]
    public async Task Spectrum_OfOnlyAFewSamples_CanBeMeasured(int sampleCount)
    {
        // Half a sample more, so rounding cannot lose one.
        var spectrum = await MeasureSpectrumAsync(new FakeSong((sampleCount + 0.5) / 44100, _ => (1, 1)));

        Assert.False(spectrum.Musical.Detail.IsEmpty);
    }

    [Fact]
    public async Task Cancelled_StopsInTheMiddle()
    {
        using var cancellation = new CancellationTokenSource();
        _decoder.Songs[Song] = new FakeSong(3600, _ =>
        {
            cancellation.Cancel();
            return (0, 0);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _analysis.GetGraphAsync(Song, cancellation.Token));
    }

    [Fact]
    public async Task SameFile_IsReadOnlyOnce()
    {
        _decoder.Songs[Song] = FakeSong.Tone(1, 440);

        var first = await _analysis.GetGraphAsync(Song, CancellationToken.None);
        var second = await _analysis.GetGraphAsync(Song, CancellationToken.None);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Same(first.Graph, second.Graph);
        Assert.Equal((true, false), (first.IsNew, second.IsNew));
        Assert.Equal(1, _decoder.OpenCount);
    }

    [Fact]
    public async Task PreparedFile_IsNotReadAgain()
    {
        _decoder.Songs[Song] = FakeSong.Tone(1, 440);
        await _analysis.PrepareAsync(Song, CancellationToken.None);
        await _analysis.PrepareAsync(Song, CancellationToken.None);

        var found = await _analysis.GetGraphAsync(Song, CancellationToken.None);

        Assert.False(found?.IsNew);
        Assert.Equal(1, _decoder.OpenCount);
    }

    [Fact]
    public async Task ChangedFile_IsReadAgain()
    {
        _decoder.Songs[Song] = FakeSong.Tone(1, 440);
        await _analysis.GetGraphAsync(Song, CancellationToken.None);

        _store.Stamp = new FileStamp(101, DateTime.UnixEpoch);
        await _analysis.GetGraphAsync(Song, CancellationToken.None);

        Assert.Equal(2, _decoder.OpenCount);
    }

    [Fact]
    public async Task FileThatFailsHalfway_IsShownButNotStored()
    {
        _decoder.Songs[Song] = FakeSong.Tone(1, 440) with { HasFailed = true };

        Assert.NotNull(await _analysis.GetGraphAsync(Song, CancellationToken.None));
        Assert.False(_store.Contains(Song));
    }

    [Fact]
    public async Task FileThatChangesOrGoesMeanwhile_IsNotStored()
    {
        _decoder.Songs[Song] = new FakeSong(1, _ =>
        {
            _store.Stamp = null;
            return (0, 0);
        });

        Assert.NotNull(await _analysis.GetGraphAsync(Song, CancellationToken.None));
        Assert.False(_store.Contains(Song));
    }

    private static byte[] MiddleColumn(ReadOnlySpan<byte> picture, int rowCount) =>
        picture.Slice(picture.Length / rowCount / 2 * rowCount, rowCount).ToArray();

    private static double ShareOfStrongest(byte[] column) => (Array.IndexOf(column, column.Max()) + 0.5) / column.Length;

    private async Task<Waveform> MeasureWaveformAsync(FakeSong song) => (await MeasureAsync(song)).Waveform;

    private async Task<AudioSpectrum> MeasureSpectrumAsync(FakeSong song) => (await MeasureAsync(song)).Spectrum;

    // Under a path of its own each time, so nothing stored is in the way.
    private async Task<SoundGraph> MeasureAsync(FakeSong song)
    {
        var path = $"{_decoder.Songs.Count}.flac";
        _decoder.Songs[path] = song;
        var found = await _analysis.GetGraphAsync(path, CancellationToken.None);
        Assert.NotNull(found);
        return found.Graph;
    }
}
