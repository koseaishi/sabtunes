using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class PlaylistOrderTests
{
    [Theory]
    [InlineData(null, "b2 none b1 a")]
    [InlineData(AlbumSortOrder.Artist, "a b1 b2 none")]
    [InlineData(AlbumSortOrder.ArtistDescending, "none b1 b2 a")]
    [InlineData(AlbumSortOrder.YearOldest, "b1 b2 a none")]
    [InlineData(AlbumSortOrder.YearNewest, "a b1 b2 none")]
    public void Songs_AreSorted_WithAlbumsInOrderAndUnknownYearsLast(AlbumSortOrder? order, string expected)
    {
        var songs = new[]
        {
            TestTracks.Create("b2", trackNumber: 2) with { Artist = "The Beatles", Year = 1969 },
            TestTracks.Create("none") with { Artist = "Zed", Year = 0 },
            TestTracks.Create("b1", trackNumber: 1) with { Artist = "The Beatles", Year = 1969 },
            TestTracks.Create("a") with { Artist = "abba", Year = 1980 },
        };

        var sorted = PlaylistOrder.Apply(songs, song => song, order);

        Assert.Equal(expected, string.Join(' ', sorted.Select(song => song.Title)));
    }

    [Theory]
    [InlineData(null, "b2 b1 c1 a1")]
    [InlineData(AlbumSortOrder.Artist, "a1 b1 b2 c1")]
    [InlineData(AlbumSortOrder.YearNewest, "c1 b1 b2 a1")]
    public void AlbumView_KeepsAlbumsTogether_AlsoWithGuests(AlbumSortOrder? order, string expected)
    {
        var songs = TestTracks.Many("b2", "c1", "b1", "a1").Select(song => song with
        {
            Artist = song.Title == "b2" ? "Zed" : song.Title[..1],
            AlbumArtist = song.Title[..1],
            TrackNumber = song.Title[1] - '0',
            Year = 1980 + song.Title[0],
        }).ToList();

        var sorted = PlaylistOrder.Arrange(songs, song => song, new PageView { ShowsAlbums = true, Order = order });

        Assert.Equal(expected, string.Join(' ', sorted.Select(song => song.Title)));
    }

    [Fact]
    public void AlbumsWithTheSameNameAndYear_AreNotMixed()
    {
        var songs = TestTracks.Many("b1", "a2", "a1", "b2")
            .Select(song => song with { AlbumArtist = song.Title[..1], Album = "Greatest Hits", TrackNumber = song.Title[1] - '0' })
            .ToList();

        var sorted = PlaylistOrder.Apply(songs, song => song, AlbumSortOrder.YearNewest);

        Assert.Equal(["a1", "a2", "b1", "b2"], sorted.Select(song => song.Title));
    }

    [Fact]
    public void KanjiAlbumArtist_IsRead_AlsoOnAnAlbumWithOnlyAGuestsSong()
    {
        var songs = new[]
        {
            TestTracks.Create("own") with { Artist = "雪国", AlbumArtist = "雪国", Album = "One", ArtistReading = "ゆきぐに" },
            TestTracks.Create("guest") with { Artist = "Guest", AlbumArtist = "雪国", Album = "Two" },
        };

        var albums = PlaylistOrder.FindAlbums(songs, song => song, AlbumSortOrder.Artist);

        Assert.All(albums, album => Assert.Equal("ゆきぐに", album.Summary.ArtistReading));
    }

    [Fact]
    public void KanjiArtist_IsSortedByItsReading()
    {
        var songs = new[]
        {
            TestTracks.Create("yuki") with { Artist = "雪国", ArtistReading = "ゆきぐに" },
            TestTracks.Create("rin") with { Artist = "りん" },
            TestTracks.Create("ame") with { Artist = "あめ" },
        };

        var sorted = PlaylistOrder.Apply(songs, song => song, AlbumSortOrder.Artist);

        Assert.Equal(["ame", "yuki", "rin"], sorted.Select(song => song.Title));
    }

    [Fact]
    public void Format_SortsSongs_AndAlbumsByAllTheirSongs()
    {
        var songs = new[]
        {
            TestTracks.Create("mp3") with { Album = "Mixed", Format = AudioFormats.Mp3 },
            TestTracks.Create("flac") with { Album = "Mixed", Format = AudioFormats.Flac16 },
            TestTracks.Create("wav") with { Album = "Pure", Format = AudioFormats.Wav },
        };

        var sorted = PlaylistOrder.Apply(songs, song => song, AlbumSortOrder.Format);
        var albums = PlaylistOrder.FindAlbums(songs, song => song, AlbumSortOrder.Format);

        Assert.Equal(["flac", "wav", "mp3"], sorted.Select(song => song.Title));
        Assert.Equal(["Pure", "Mixed"], albums.Select(album => album.Summary.Title));
    }
}
