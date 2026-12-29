using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class TrackFactoryTests
{
    private static readonly AudioFileInfo File =
        new(@"C:\Music\Artist\Album\01 Song Name.flac", new FileStamp(1234, new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc)));

    [Fact]
    public void Create_EmptyTitle_UsesFileNameWithoutExtension()
    {
        var track = TrackFactory.Create(File, new TrackTags { Title = "  " });

        Assert.Equal("01 Song Name", track.Title);
    }

    [Fact]
    public void Create_EmptyAlbumArtist_FallsBackToArtist()
    {
        var track = TrackFactory.Create(File, new TrackTags { Artist = "Björk", AlbumArtist = "" });

        Assert.Equal("Björk", track.AlbumArtist);
    }

    [Fact]
    public void Create_TagsWithSurroundingWhitespace_AreTrimmed()
    {
        var track = TrackFactory.Create(File, new TrackTags { Album = "  Homogenic ", Genre = " Electronic " });

        Assert.Equal("Homogenic", track.Album);
        Assert.Equal("Electronic", track.Genre);
    }

    [Fact]
    public void Create_CopiesFileStamp()
    {
        var track = TrackFactory.Create(File, new TrackTags());

        Assert.Equal(File.Path, track.Path);
        Assert.Equal(File.Stamp.SizeBytes, track.SizeBytes);
        Assert.Equal(File.Stamp.ModifiedUtc, track.ModifiedUtc);
    }

    [Fact]
    public void Create_CopiesTheFormat() =>
        Assert.Equal(AudioFormats.Alac, TrackFactory.Create(File, new TrackTags { Format = AudioFormats.Alac }).Format);
}
