using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Plugins.CoverSearch;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Plugins;

public sealed class CoverFilesTests : IDisposable
{
    private static readonly byte[] Picture = TestImages.CreatePng(Colors.Red);

    private readonly TemporaryDirectory _directory = new();
    private readonly FakePluginLibrary _library = new();
    private readonly CoverFiles _files;

    public CoverFilesTests()
    {
        _files = new CoverFiles(Path.Join(_directory.Path, "data"), _library, NullLogger.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task AddToAlbumFoldersAsync_AlbumInDiscFolders_AddsToEach()
    {
        AddTrack(@"Album\CD1\1.flac", "Album");
        AddTrack(@"Album\CD2\1.flac", "Album");
        var album = Assert.Single(AlbumToCover.From(_library.Tracks));

        Assert.Null(await _files.FindObstacleAsync(album, CancellationToken.None));
        Assert.True(await _files.AddToAlbumFoldersAsync(album, Picture));

        Assert.Equal(Picture, File.ReadAllBytes(Path.Join(_directory.Path, @"Album\CD1\cover.png")));
        Assert.Equal(Picture, File.ReadAllBytes(Path.Join(_directory.Path, @"Album\CD2\cover.png")));
    }

    [Fact]
    public async Task AddToAlbumFoldersAsync_CoverThereAlready_LeavesItAlone()
    {
        AddTrack(@"Album\1.flac", "Album");
        var existing = Path.Join(_directory.Path, @"Album\cover.png");
        File.WriteAllText(existing, "mine");
        var album = Assert.Single(AlbumToCover.From(_library.Tracks));

        Assert.Contains("cover.png", await _files.FindObstacleAsync(album, CancellationToken.None), StringComparison.Ordinal);
        Assert.False(await _files.AddToAlbumFoldersAsync(album, Picture));

        Assert.Equal("mine", File.ReadAllText(existing));
        Assert.Equal([existing], Directory.GetFiles(Path.GetDirectoryName(existing)!));
    }

    [Fact]
    public async Task AddToAlbumFoldersAsync_OneDiscHasACover_TheOtherStillGetsOne()
    {
        AddTrack(@"Album\CD1\1.flac", "Album");
        AddTrack(@"Album\CD2\1.flac", "Album");
        File.WriteAllText(Path.Join(_directory.Path, @"Album\CD1\cover.png"), "mine");

        Assert.False(await _files.AddToAlbumFoldersAsync(Assert.Single(AlbumToCover.From(_library.Tracks)), Picture));

        Assert.Equal("mine", File.ReadAllText(Path.Join(_directory.Path, @"Album\CD1\cover.png")));
        Assert.Equal(Picture, File.ReadAllBytes(Path.Join(_directory.Path, @"Album\CD2\cover.png")));
        Assert.Empty(Directory.GetFiles(_directory.Path, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task FindObstacleAsync_FolderSharedWithAnotherAlbum_IsOne()
    {
        AddTrack(@"Loose\1.flac", "Album");
        AddTrack(@"Loose\2.flac", "Other");

        Assert.NotNull(await _files.FindObstacleAsync(AlbumToCover.From(_library.Tracks)[0], CancellationToken.None));
    }

    [Fact]
    public async Task KeepAsync_NamesTheFileAfterWhatItIs()
    {
        var cover = new FoundCover(Guid.NewGuid(), "", "", "");

        var png = await _files.KeepAsync(cover, Picture);
        var jpeg = await _files.KeepAsync(cover, [0xFF, 0xD8, 0xFF]);

        Assert.Equal(".png", Path.GetExtension(png));
        Assert.Equal(".jpg", Path.GetExtension(jpeg));
        Assert.Equal(Picture, File.ReadAllBytes(png));
    }

    [Fact]
    public void AlbumToCover_From_IgnoresCaseAsTheLibraryDoes()
    {
        _library.Add(@"C:\a\1.flac", "Album");
        _library.Add(@"C:\a\2.flac", "ALBUM ");
        _library.Add(@"C:\b\1.flac", "Album", artist: "Someone else");

        Assert.Equal([2, 1], AlbumToCover.From(_library.Tracks).Select(album => album.Tracks.Count));
    }

    private void AddTrack(string path, string album)
    {
        var fullPath = Path.Join(_directory.Path, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _library.Add(fullPath, album);
    }
}
