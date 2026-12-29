using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Audio;

namespace Sabtunes.Tests.Infrastructure;

public sealed class SoundGraphStoreTests : IDisposable
{
    private const string Song = @"C:\M\1.flac";
    private const int ColumnCount = 14400;

    private static readonly FileStamp Stamp = new(1000, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

    private readonly TemporaryDirectory _directory = new();
    private readonly SoundGraphStore _store;

    public SoundGraphStoreTests() =>
        _store = new SoundGraphStore(new StoragePaths(_directory.Path), NullLogger<SoundGraphStore>.Instance);

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Load_AfterSave_LooksTheSame()
    {
        var graph = CreateGraph();
        _store.Save(Song, Stamp, graph);

        var loaded = _store.Load(Song.ToLowerInvariant(), Stamp);

        Assert.NotNull(loaded);
        Assert.Equal(graph.Spectrum.SampleRate, loaded.Spectrum.SampleRate);
        Assert.Equal(graph.Spectrum.ColumnsPerSecond, loaded.Spectrum.ColumnsPerSecond);
        foreach (var channel in Enum.GetValues<SoundChannel>())
        {
            Assert.Equal(graph.Waveform.GetPackedLevels(channel).ToArray(), loaded.Waveform.GetPackedLevels(channel).ToArray());
        }

        AssertSimilar(graph.Spectrum.Musical, loaded.Spectrum.Musical);
        AssertSimilar(graph.Spectrum.Technical, loaded.Spectrum.Technical);
    }

    [Fact]
    public void DeleteOthers_KeepsTheSongsNamed_AlsoWhileTheyAreWritten()
    {
        var graph = CreateGraph();
        _store.Save(Song, Stamp, graph);
        _store.Save("other", Stamp, graph);
        var written = _store.GetGraphPath(Song) + ".tmp";
        File.WriteAllBytes(written, []);

        _store.DeleteOthers([Song.ToLowerInvariant()]);

        Assert.True(_store.Contains(Song, Stamp));
        Assert.True(File.Exists(written));
        Assert.False(_store.Contains("other", Stamp));
    }

    [Fact]
    public void Save_FourMinutes_StaysFarBelowAMegabyte()
    {
        _store.Save(Song, Stamp, CreateGraph());

        Assert.InRange(new FileInfo(_store.GetGraphPath(Song)).Length, 1, 700_000);
    }

    [Fact]
    public void Load_FileChangedSince_GivesNothing()
    {
        _store.Save(Song, Stamp, CreateGraph());

        Assert.Null(_store.Load(Song, Stamp with { SizeBytes = 1001 }));
        Assert.Null(_store.Load(Song, Stamp with { ModifiedUtc = Stamp.ModifiedUtc.AddSeconds(1) }));
    }

    [Fact]
    public void Contains_TellsVersionsApart_AndDoesNotCountAsUse()
    {
        Assert.False(_store.Contains(Song, Stamp));
        _store.Save(Song, Stamp, CreateGraph());
        var longAgo = DateTime.UtcNow.AddYears(-2);
        File.SetLastWriteTimeUtc(_store.GetGraphPath(Song), longAgo);

        Assert.True(_store.Contains(Song, Stamp));
        Assert.False(_store.Contains(Song, Stamp with { SizeBytes = 1001 }));
        Assert.Equal(longAgo, File.GetLastWriteTimeUtc(_store.GetGraphPath(Song)));

        File.WriteAllBytes(_store.GetGraphPath(Song), []);
        Assert.False(_store.Contains(Song, Stamp));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(5000)]
    public void Load_DamagedFile_GivesNothing(int length)
    {
        _store.Save(Song, Stamp, CreateGraph());
        using (var file = File.OpenWrite(_store.GetGraphPath(Song)))
        {
            file.SetLength(length);
        }

        Assert.Null(_store.Load(Song, Stamp));
    }

    [Fact]
    public void Save_ChangedSong_ReplacesTheOldGraph()
    {
        _store.Save(Song, Stamp, CreateGraph());
        _store.Save(Song, Stamp with { SizeBytes = 1001 }, CreateGraph());

        Assert.Single(Directory.GetFiles(_directory.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Delete_RemovesOnlyThoseSongs()
    {
        _store.Save(Song, Stamp, CreateGraph());
        _store.Save(@"C:\M\2.flac", Stamp, CreateGraph());

        _store.Delete([Song, @"C:\M\never played.flac"]);

        Assert.Null(_store.Load(Song, Stamp));
        Assert.NotNull(_store.Load(@"C:\M\2.flac", Stamp));
    }

    [Fact]
    public void DeleteUnused_KeepsWhatWasPlayedSince()
    {
        const string Forgotten = @"C:\M\2.flac";
        var longAgo = DateTime.UtcNow.AddYears(-2);
        foreach (var song in new[] { Song, Forgotten })
        {
            _store.Save(song, Stamp, CreateGraph());
            File.SetLastWriteTimeUtc(_store.GetGraphPath(song), longAgo);
        }

        Assert.NotNull(_store.Load(Song, Stamp));
        Assert.Null(_store.FindLastCleanUp());
        var count = _store.DeleteUnused(DateTime.UtcNow.AddYears(-1), CancellationToken.None);

        Assert.Equal(1, count);
        Assert.True(File.Exists(_store.GetGraphPath(Song)));
        Assert.False(File.Exists(_store.GetGraphPath(Forgotten)));
        Assert.NotNull(_store.FindLastCleanUp());
    }

    [Fact]
    public void DeleteUnused_Cancelled_IsNotMarkedAsDone()
    {
        _store.Save(Song, Stamp, CreateGraph());

        Assert.Throws<OperationCanceledException>(() => _store.DeleteUnused(DateTime.UtcNow, new CancellationToken(canceled: true)));

        Assert.Null(_store.FindLastCleanUp());
    }

    [Fact]
    public void DeleteUnused_Again_RemovesHalfWrittenFilesToo_AndRenewsTheMark()
    {
        _store.DeleteUnused(DateTime.UtcNow, CancellationToken.None);
        var marker = Directory.GetFiles(_directory.Path, "*", SearchOption.AllDirectories).Single();
        var longAgo = DateTime.UtcNow.AddYears(-2);
        File.SetLastWriteTimeUtc(marker, longAgo);
        var halfWritten = _store.GetGraphPath(Song) + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(halfWritten) ?? "");
        File.WriteAllBytes(halfWritten, [1]);
        File.SetLastWriteTimeUtc(halfWritten, longAgo);

        Assert.Equal(1, _store.DeleteUnused(DateTime.UtcNow.AddYears(-1), CancellationToken.None));

        Assert.False(File.Exists(halfWritten));
        Assert.True(_store.FindLastCleanUp() > longAgo);
    }

    [Fact]
    public void DeleteUnused_NothingStoredYet_DeletesNothing() =>
        Assert.Equal(0, _store.DeleteUnused(DateTime.UtcNow, CancellationToken.None));

    [Fact]
    public void FindStamp_MissingFile_GivesNothing() => Assert.Null(_store.FindStamp(Path.Join(_directory.Path, "none.flac")));

    private static void AssertSimilar(SpectrumPicture expected, SpectrumPicture actual)
    {
        Assert.Equal(expected.Detail.Length, actual.Detail.Length);
        var difference = 0.0;
        for (var i = 0; i < expected.Detail.Length; i++)
        {
            difference += Math.Abs(expected.Detail[i] - actual.Detail[i]);
        }

        // Of 255 steps.
        Assert.InRange(difference / expected.Detail.Length, 0, 5);
    }

    // Waves with some noise on top, which is what music looks like to a JPEG.
    private static SoundGraph CreateGraph()
    {
        var random = new Random(1);
        byte[] Picture(int rowCount) => Enumerable.Range(0, ColumnCount * rowCount)
            .Select(i => (byte)(120 + (60 * Math.Sin(i / rowCount / 9.0) * Math.Cos(i % rowCount / 7.0)) + random.Next(15)))
            .ToArray();
        var levels = Enumerable.Range(0, Waveform.ChannelCount).Select(_ =>
        {
            var channel = new byte[Waveform.MostSlices];
            random.NextBytes(channel);
            return channel;
        });
        return new SoundGraph(
            new Waveform(levels.ToArray()),
            AudioSpectrum.Create(44100, 60, Picture(MusicalScale.RowCount), Picture(AudioSpectrum.TechnicalRowCount)));
    }
}
