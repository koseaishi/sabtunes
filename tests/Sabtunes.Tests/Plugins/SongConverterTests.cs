using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Plugins.Converter;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Plugins;

public sealed class SongConverterTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly FakeFfmpeg _ffmpeg = new();
    private readonly List<string> _commands = [];
    private readonly SongToConvert _song;
    private readonly ConversionJob _job;

    public SongConverterTests()
    {
        _song = new SongToConvert(Path.Join(_directory.Path, "1.flac"), @"Album\1");
        File.WriteAllText(_song.Path, "original");
        _job = new ConversionJob(TargetFormat.All[0], Path.Join(_directory.Path, "out"));
    }

    private string Album => Path.Join(_job.Folder, "Album");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task Convert_WritesTheFileAndKeepsTheOriginal()
    {
        Assert.Equal(ConversionOutcome.Converted, await ConvertAsync());

        Assert.Equal(["1.mp3"], FilesOfAlbum());
        Assert.Equal("converted", File.ReadAllText(Path.Join(Album, "1.mp3")));
        Assert.Equal("original", File.ReadAllText(_song.Path));
    }

    [Fact]
    public async Task Convert_FineAsItIs_IsCopied()
    {
        _ffmpeg.Facts["1.flac"] = new SongFacts { Codec = "flac", SampleRate = 44_100, BitDepth = 16 };
        var job = _job with { Format = TargetFormat.All.Single(format => format.IsLossless) };

        Assert.Equal(
            ConversionOutcome.Copied,
            await new SongConverter(_ffmpeg, NullLogger.Instance).ConvertAsync(_song, job, _commands.Add, CancellationToken.None));

        Assert.Equal("original", File.ReadAllText(Path.Join(Album, "1.flac")));
        Assert.Empty(_ffmpeg.Requests);
    }

    [Fact]
    public async Task Convert_FileIsThere_IsLeftAlone()
    {
        Directory.CreateDirectory(Album);
        File.WriteAllText(Path.Join(Album, "1.mp3"), "mine");

        Assert.Equal(ConversionOutcome.AlreadyThere, await ConvertAsync());

        Assert.Equal("mine", File.ReadAllText(Path.Join(Album, "1.mp3")));
    }

    [Fact]
    public async Task Convert_IntoTheOriginalsOwnFolder_LeavesTheOriginalAlone()
    {
        var job = new ConversionJob(TargetFormat.All.Single(format => format.IsLossless), _directory.Path);

        var outcome = await new SongConverter(_ffmpeg, NullLogger.Instance)
            .ConvertAsync(_song with { Name = "1" }, job, _commands.Add, CancellationToken.None);

        Assert.Equal(ConversionOutcome.AlreadyThere, outcome);
        Assert.Equal("original", File.ReadAllText(_song.Path));
    }

    [Fact]
    public async Task Convert_CoverIsDamaged_KeepsTheMusic()
    {
        _ffmpeg.FailsOnCovers = true;
        _ffmpeg.Facts["1.flac"] = FakeFfmpeg.HighResolution with { HasCover = true };

        Assert.Equal(ConversionOutcome.ConvertedWithoutCover, await ConvertAsync());
        Assert.Equal(["ffmpeg 1.flac Keep", "ffmpeg 1.flac LeaveOut"], _commands);
        Assert.Equal(["1.mp3"], FilesOfAlbum());
    }

    [Fact]
    public async Task Convert_FfmpegComplains_SaysTheOriginalMayBeDamaged()
    {
        _ffmpeg.Problems = "invalid residual";

        Assert.Equal(ConversionOutcome.ConvertedFromDamaged, await ConvertAsync());
    }

    [Fact]
    public async Task Convert_Fails_LeavesNoHalfFile()
    {
        _ffmpeg.Broken = ["1.flac"];

        await Assert.ThrowsAsync<ConversionException>(ConvertAsync);

        Assert.Empty(FilesOfAlbum());
    }

    [Fact]
    public async Task Convert_Stopped_HalfFileIsGoneWhenCancelReturns()
    {
        _ffmpeg.Gate = new TaskCompletionSource().Task;
        using var stopping = new CancellationTokenSource();
        var converting = new SongConverter(_ffmpeg, NullLogger.Instance).ConvertAsync(_song, _job, _commands.Add, stopping.Token);
        var half = Path.Join(Album, "1.mp3" + SongConverter.UnfinishedExtension);
        await _ffmpeg.FirstWritten.Task;
        Assert.True(File.Exists(half));

        await stopping.CancelAsync();

        Assert.False(File.Exists(half));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => converting);
    }

    [Fact]
    public async Task Convert_Missing_SaysSo()
    {
        File.Delete(_song.Path);

        await Assert.ThrowsAsync<ConversionException>(ConvertAsync);
    }

    [Fact]
    public void Covers_AreBroughtAlongOnce()
    {
        Directory.CreateDirectory(Album);
        File.WriteAllText(Path.Join(_directory.Path, "Cover.jpg"), "new");
        File.WriteAllText(Path.Join(_directory.Path, "folder.png"), "new");
        File.WriteAllText(Path.Join(Album, "folder.png"), "mine");

        var covers = new FolderCovers(NullLogger.Instance);
        covers.Copy(_song, _job.Folder);
        covers.Copy(_song with { Name = @"Album\2" }, _job.Folder);

        Assert.Equal("new", File.ReadAllText(Path.Join(Album, "cover.jpg")));
        Assert.Equal("mine", File.ReadAllText(Path.Join(Album, "folder.png")));
    }

    private Task<ConversionOutcome> ConvertAsync() =>
        new SongConverter(_ffmpeg, NullLogger.Instance).ConvertAsync(_song, _job, _commands.Add, CancellationToken.None);

    private List<string?> FilesOfAlbum() => Directory.GetFiles(Album).Select(Path.GetFileName).ToList();
}
