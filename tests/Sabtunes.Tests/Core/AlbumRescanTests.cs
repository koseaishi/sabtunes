using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Library;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class AlbumRescanTests
{
    private const long AlbumId = 7;
    private const string MusicRoot = @"C:\Music";

    private readonly FakeAudioFileSource _files = new();
    private readonly FakeTagReader _tagReader = new();
    private readonly InMemoryLibraryRepository _repository = new();
    private readonly LibraryScanService _service;
    private readonly string _first;
    private readonly string _second;

    public AlbumRescanTests()
    {
        _service = new LibraryScanService(_files, _tagReader, _repository, new FakeSoundGraphStore(), TimeProvider.System, NullLogger<LibraryScanService>.Instance);
        _first = _files.AddFile(MusicRoot, @"A\01.flac").Path;
        _second = _files.AddFile(MusicRoot, @"A\02.flac").Path;
    }

    [Fact]
    public async Task RescanAlbumsAsync_UnchangedFiles_ReadsThemAgainAndNothingElse()
    {
        _files.AddFile(MusicRoot, @"B\01.flac");
        await ScanLibraryAsync();

        var result = await RescanAsync();

        Assert.Equal(2, result.TracksUpdated);
        Assert.Equal([_first, _second], _tagReader.ReadPaths.Order());
        Assert.Equal([AlbumId], _repository.ArtworkReset);
    }

    [Fact]
    public async Task RescanAlbumsAsync_NewFileBesideTheAlbum_IsAdded_ButNotFromSubfolders()
    {
        await ScanLibraryAsync();
        var added = _files.AddFile(MusicRoot, @"A\03.flac").Path;
        var below = _files.AddFile(MusicRoot, @"A\Live\01.flac").Path;

        await RescanAsync();

        Assert.Contains(added, _repository.Tracks.Keys);
        Assert.DoesNotContain(below, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task RescanAlbumsAsync_UnchangedTrackOfAnotherAlbumInTheFolder_IsNotReadAgain()
    {
        var other = _files.AddFile(MusicRoot, @"A\other.flac").Path;
        await ScanLibraryAsync();

        await RescanAsync();

        Assert.DoesNotContain(other, _tagReader.ReadPaths);
        Assert.Contains(other, _repository.Tracks.Keys);
    }

    [Fact]
    public async Task RescanAlbumsAsync_DeletedFile_RemovesTrack()
    {
        await ScanLibraryAsync();
        _files.RemoveFile(MusicRoot, _second);

        var result = await RescanAsync();

        Assert.Equal(1, result.TracksRemoved);
        Assert.Equal([_first], _repository.Tracks.Keys);
    }

    [Fact]
    public async Task RescanAlbumsAsync_DriveUnplugged_KeepsTracksAndCover()
    {
        await ScanLibraryAsync();
        _files.UnavailableRoots.Add(MusicRoot);
        _files.UnavailableRoots.Add(Path.GetDirectoryName(_first)!);

        var result = await RescanAsync();

        Assert.Equal(0, result.TracksRemoved);
        Assert.Equal(2, _repository.Tracks.Count);
        Assert.Empty(_repository.ArtworkReset);
    }

    // The album holds the tracks of folder A named 01 and 02.
    private async Task ScanLibraryAsync()
    {
        await _service.ScanAsync([MusicRoot], progress: null, CancellationToken.None);
        _repository.AlbumTracks[AlbumId] = [_repository.Tracks[_first], _repository.Tracks[_second]];
        _tagReader.ReadPaths.Clear();
    }

    private Task<ScanResult> RescanAsync() =>
        _service.RescanAlbumsAsync([AlbumId], [MusicRoot], progress: null, CancellationToken.None);
}
