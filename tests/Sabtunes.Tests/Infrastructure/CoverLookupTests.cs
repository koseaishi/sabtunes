using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Artwork;
using Sabtunes.Infrastructure.Data;

namespace Sabtunes.Tests.Infrastructure;

public sealed class CoverLookupTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly CoverOverrideRepository _overrides;
    private readonly TagLibArtworkReader _reader;

    public CoverLookupTests()
    {
        var factory = new SqliteConnectionFactory(new StoragePaths(_directory.Path));
        new LibraryRepository(factory).Initialize();
        _overrides = new CoverOverrideRepository(factory);
        _reader = new TagLibArtworkReader(_overrides, NullLogger<TagLibArtworkReader>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void DiscFolder_FindsTheCoverInTheAlbumFolderAbove()
    {
        var track = File(@"Album\CD1\01.mp3");
        File(@"Album\cover.png", "above");

        Assert.Equal("above", Read(track));
    }

    [Fact]
    public void ScansFolder_WithAnyName_IsSearched_AndTheBackIsSkipped()
    {
        var track = File(@"Album\01.mp3");
        File(@"Album\Artwork Scans\Back.jpg", "back");
        File(@"Album\Artwork Scans\Front.jpg", "front");

        Assert.Equal("front", Read(track));
    }

    [Fact]
    public void AnotherAlbumInsideTheFolder_IsNotArtwork()
    {
        var track = File(@"Album\01.mp3");
        File(@"Album\Bonus\01.mp3");
        File(@"Album\Bonus\cover.jpg", "other album");

        Assert.Null(_reader.ReadCover(track));
    }

    [Fact]
    public void ChosenCover_WinsOverFiles_UntilCleared_AndIsStored()
    {
        var track = File(@"Album\01.mp3");
        File(@"Album\cover.jpg", "found");
        var chosen = File(@"Elsewhere\mine.webp", "chosen");
        var folders = new[] { Path.Join(_directory.Path, "Album") + Path.DirectorySeparatorChar };

        _overrides.Set(folders, chosen);
        var stored = new CoverOverrideRepository(new SqliteConnectionFactory(new StoragePaths(_directory.Path)));

        Assert.Equal("chosen", Read(track));
        Assert.Equal(chosen, stored.Find(Path.Join(_directory.Path, "ALBUM")));

        _overrides.Clear(folders);
        Assert.Equal("found", Read(track));
    }

    private string? Read(string track) =>
        _reader.ReadCover(track) is { } bytes ? System.Text.Encoding.UTF8.GetString(bytes) : null;

    private string File(string relative, string content = "")
    {
        var path = Path.Join(_directory.Path, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, content);
        return path;
    }
}
