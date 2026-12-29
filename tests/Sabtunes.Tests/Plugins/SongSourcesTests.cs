using Sabtunes.Plugins.Converter;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Plugins;

public sealed class SongSourcesTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(@"E:\Music\Artist\Album\1.flac", @"Artist\Album\1")]
    [InlineData(@"E:\Music\More\Album\1. Song.flac", @"Album\1. Song")]
    [InlineData(@"E:\Musical\Album\1.flac", @"Album\1")]
    [InlineData(@"F:\1.flac", "1")]
    public void FromTracks_KeepsTheFoldersBelowTheMusicFolder(string path, string name)
    {
        var track = new FakePluginLibrary().Add(path, "Album");

        Assert.Equal([new SongToConvert(path, name)], SongSources.FromTracks([track], [@"E:\Music", @"E:\Music\More\"]));
    }

    [Fact]
    public void FromTracks_MusicFolderIsADrive_KeepsAllFolders()
    {
        var track = new FakePluginLibrary().Add(@"E:\Artist\Album\1.flac", "Album");

        Assert.Equal(@"Artist\Album\1", SongSources.FromTracks([track], [@"E:\"]).Single().Name);
    }

    [Fact]
    public void FromFolder_FindsMixedMusicAndLeavesOutWhatWasConverted()
    {
        var folder = Path.Join(_directory.Path, "Mixed");
        foreach (var file in new[] { "b.MP3", @"Disc 1\a.flac", @"Disc 1\cover.jpg", @"Converted\Mixed\b.mp3" })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Join(folder, file))!);
            File.WriteAllText(Path.Join(folder, file), "");
        }

        Assert.Equal([@"Mixed\b", @"Mixed\Disc 1\a"], NamesIn(folder, Path.Join(folder, "Converted")));
        Assert.Equal(3, NamesIn(folder, folder).Count);
    }

    [Fact]
    public void Claim_SameNameTwice_GetsANumber()
    {
        var names = new NameClaims();

        Assert.Equal(["a", "A (2)", "a (3)"], new List<string> { names.Claim("a"), names.Claim("A"), names.Claim("a") });
    }

    private static List<string> NamesIn(string folder, string destination) =>
        SongSources.FromFolder(folder, destination, CancellationToken.None).Select(song => song.Name).Order().ToList();
}
