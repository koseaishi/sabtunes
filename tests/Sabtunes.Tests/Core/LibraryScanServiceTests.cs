using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Library;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class LibraryScanServiceTests
{
    private const string MusicRoot = @"C:\Music";
    private const string ExternalRoot = @"E:\External";

    private readonly FakeAudioFileSource _files = new();
    private readonly FakeTagReader _tagReader = new();
    private readonly InMemoryLibraryRepository _repository = new();
    private readonly FakeSoundGraphStore _soundGraphs = new();
    private readonly LibraryScanService _service;

    public LibraryScanServiceTests()
    {
        _service = new LibraryScanService(
            _files,
            _tagReader,
            _repository,
            _soundGraphs,
            TimeProvider.System,
            NullLogger<LibraryScanService>.Instance);
    }

    [Fact]
    public async Task ScanAsync_NewFiles_StoresTracksAndRebuildsAlbums()
    {
        _files.AddFile(MusicRoot, @"A\01.flac");
        _files.AddFile(MusicRoot, @"A\02.flac");

        var result = await ScanAsync(MusicRoot);

        Assert.Equal(2, result.FilesFound);
        Assert.Equal(2, result.TracksUpdated);
        Assert.Equal(2, _repository.Tracks.Count);
        Assert.Equal(1, _repository.RebuildCount);
    }

    [Fact]
    public async Task ScanAsync_UnchangedFiles_DoesNotReadTagsAgain()
    {
        _files.AddFile(MusicRoot, @"A\01.flac");
        await ScanAsync(MusicRoot);
        _tagReader.ReadPaths.Clear();

        var result = await ScanAsync(MusicRoot);

        Assert.Equal(0, result.TracksUpdated);
        Assert.Empty(_tagReader.ReadPaths);
    }

    [Fact]
    public async Task ScanAsync_ModifiedFile_ReadsOnlyThatFile()
    {
        _files.AddFile(MusicRoot, @"A\01.flac");
        var changed = _files.AddFile(MusicRoot, @"A\02.flac");
        await ScanAsync(MusicRoot);
        _tagReader.ReadPaths.Clear();
        _files.RemoveFile(MusicRoot, changed.Path);
        _files.AddFile(MusicRoot, @"A\02.flac", size: 999);

        var result = await ScanAsync(MusicRoot);

        Assert.Equal(1, result.TracksUpdated);
        Assert.Equal([changed.Path], _tagReader.ReadPaths);
    }

    [Fact]
    public async Task ScanAsync_DeletedFile_RemovesTrack()
    {
        var deleted = _files.AddFile(MusicRoot, @"A\01.flac");
        _files.AddFile(MusicRoot, @"A\02.flac");
        await ScanAsync(MusicRoot);
        _files.RemoveFile(MusicRoot, deleted.Path);

        var result = await ScanAsync(MusicRoot);

        Assert.Equal([deleted.Path], _soundGraphs.Deleted);
        Assert.Equal(1, result.TracksRemoved);
        Assert.DoesNotContain(deleted.Path, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task ScanAsync_UnavailableRoot_KeepsItsTracks()
    {
        var external = _files.AddFile(ExternalRoot, @"B\01.flac");
        await ScanAsync(MusicRoot, ExternalRoot);
        _files.UnavailableRoots.Add(ExternalRoot);

        var result = await ScanAsync(MusicRoot, ExternalRoot);

        Assert.Equal(0, result.TracksRemoved);
        Assert.Contains(external.Path, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task ScanAsync_RootRemovedFromSettings_RemovesItsTracks()
    {
        _files.AddFile(ExternalRoot, @"B\01.flac");
        await ScanAsync(MusicRoot, ExternalRoot);

        var result = await ScanAsync(MusicRoot);

        Assert.Equal(1, result.TracksRemoved);
        Assert.Empty(_repository.Tracks);
    }

    [Fact]
    public async Task ScanAsync_UnreadableFile_SkipsItAndStoresTheRest()
    {
        var broken = _files.AddFile(MusicRoot, @"A\01.flac");
        _files.AddFile(MusicRoot, @"A\02.flac");
        _tagReader.BrokenPaths.Add(broken.Path);

        var result = await ScanAsync(MusicRoot);

        Assert.Equal(1, result.FilesFailed);
        Assert.Equal(1, result.TracksUpdated);
        Assert.DoesNotContain(broken.Path, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task ScanAsync_UnavailableDriveRoot_KeepsItsTracks()
    {
        const string DriveRoot = @"F:\";
        var external = _files.AddFile(DriveRoot, @"Music\01.flac");
        await ScanAsync(DriveRoot);
        _files.UnavailableRoots.Add(DriveRoot);

        var result = await ScanAsync(DriveRoot);

        Assert.Equal(0, result.TracksRemoved);
        Assert.Contains(external.Path, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task ScanAsync_FileThrowsUnexpectedException_SkipsItAndStoresTheRest()
    {
        var crashing = _files.AddFile(MusicRoot, @"A\01.flac");
        _files.AddFile(MusicRoot, @"A\02.flac");
        _tagReader.CrashingPaths.Add(crashing.Path);

        var result = await ScanAsync(MusicRoot);

        Assert.Equal(1, result.FilesFailed);
        Assert.Equal(1, result.TracksUpdated);
    }

    [Fact]
    public async Task ScanAsync_Cancelled_StillRebuildsAlbums()
    {
        _files.AddFile(MusicRoot, @"A\01.flac");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _service.ScanAsync([MusicRoot], progress: null, cancellation.Token));

        Assert.Equal(1, _repository.RebuildCount);
    }

    [Theory]
    [InlineData(@"E:\Music\a.mp3", @"E:\", true)]
    [InlineData(@"E:\Music\a.mp3", @"E:\Music", true)]
    [InlineData(@"E:\MusicOld\a.mp3", @"E:\Music", false)]
    [InlineData(@"e:\music\a.mp3", @"E:\Music", true)]
    [InlineData(@"E:\Music", @"E:\Music", false)]
    public void IsUnder_MatchesOnlyWholeFolderNames(string path, string root, bool expected)
    {
        Assert.Equal(expected, LibraryScanService.IsUnder(path, root));
    }

    [Fact]
    public async Task ScanAsync_OverlappingRoots_CountsEachFileOnce()
    {
        var nestedRoot = Path.Join(MusicRoot, "A");
        var file = _files.AddFile(MusicRoot, @"A\01.flac");
        _files.AddFile(nestedRoot, "01.flac");

        var result = await ScanAsync(MusicRoot, nestedRoot);

        Assert.Equal(1, result.FilesFound);
        Assert.Single(_repository.Tracks);
        Assert.Contains(file.Path, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task ScanAsync_Cancelled_Throws()
    {
        _files.AddFile(MusicRoot, @"A\01.flac");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _service.ScanAsync([MusicRoot], progress: null, cancellation.Token));
    }

    private Task<ScanResult> ScanAsync(params string[] roots) =>
        _service.ScanAsync(roots, progress: null, CancellationToken.None);
}
