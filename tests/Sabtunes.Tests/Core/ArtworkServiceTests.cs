using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class ArtworkServiceTests
{
    private static readonly DateTime Modified = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryLibraryRepository _repository = new();
    private readonly FakeArtworkReader _reader = new();
    private readonly FakeThumbnailStore _store = new();
    private readonly FakeAudioFileSource _files = new();
    private readonly ArtworkService _service;

    public ArtworkServiceTests()
    {
        _service = new ArtworkService(_repository, _reader, _store, _files, NullLogger<ArtworkService>.Instance);
    }

    [Fact]
    public void UpdateThumbnails_CoverSaved_MarksAlbumAndCountsChange()
    {
        var album = AddAlbum("a", withCover: true);

        var changed = _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Equal(1, changed);
        Assert.Equal([album], _repository.ArtworkChecked);
    }

    [Fact]
    public void UpdateThumbnails_NoCover_LeavesAlbumUncheckedForLaterFolderArt()
    {
        AddAlbum("a", withCover: false);

        var changed = _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Equal(0, changed);
        Assert.Empty(_repository.ArtworkChecked);
    }

    [Fact]
    public void UpdateThumbnails_CoverRemoved_DeletesOldThumbnailAndCountsChange()
    {
        AddAlbum("a", withCover: false);
        _store.Existing["a"] = true;

        var changed = _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Equal(1, changed);
        Assert.False(_store.Existing.ContainsKey("a"));
    }

    [Fact]
    public void UpdateThumbnails_DriveUnplugged_KeepsTheThumbnailAndTriesAgainLater()
    {
        AddAlbum("a", withCover: false);
        _store.Existing["a"] = true;
        _files.UnavailableRoots.Add(@"C:\M\a");

        var changed = _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Equal(0, changed);
        Assert.True(_store.Existing.ContainsKey("a"));
        Assert.Empty(_repository.ArtworkChecked);
    }

    [Fact]
    public void UpdateThumbnails_WriteFailed_LeavesAlbumUncheckedForRetry()
    {
        AddAlbum("a", withCover: true);
        _store.ResultsByKey["a"] = ThumbnailSaveResult.WriteFailed;

        _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Empty(_repository.ArtworkChecked);
    }

    [Fact]
    public void UpdateThumbnails_UndecodableCover_MarksAlbumSoItIsNotRetried()
    {
        var album = AddAlbum("a", withCover: true);
        _store.ResultsByKey["a"] = ThumbnailSaveResult.ImageUndecodable;

        _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Equal([album], _repository.ArtworkChecked);
    }

    [Fact]
    public void UpdateThumbnails_ReaderThrowsUnexpectedly_ContinuesWithOtherAlbums()
    {
        var crashing = AddAlbum("a", withCover: true);
        var healthy = AddAlbum("b", withCover: true);
        _reader.CrashingPaths.Add(crashing.CoverTrackPath);

        var changed = _service.UpdateThumbnails(progress: null, CancellationToken.None);

        Assert.Equal(1, changed);
        Assert.Contains(healthy, _repository.ArtworkChecked);
        Assert.Contains(crashing, _repository.ArtworkChecked);
    }

    private AlbumArtworkSource AddAlbum(string key, bool withCover)
    {
        var album = new AlbumArtworkSource(_repository.AlbumsNeedingArtwork.Count + 1, key, $@"C:\M\{key}\01.flac", Modified);
        _repository.AlbumsNeedingArtwork.Add(album);
        if (withCover)
        {
            _reader.Covers[album.CoverTrackPath] = [1, 2, 3];
        }

        return album;
    }
}
