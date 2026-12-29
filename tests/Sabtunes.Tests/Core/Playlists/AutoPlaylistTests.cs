using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class AutoPlaylistTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Track Old = Song("old", "Radiohead", "OK Computer", 1997, "Rock");
    private static readonly Track New = Song("new", "Ado", "Zanmu", 2024, "J-Pop");
    private static readonly Track Mid = Song("mid", "Utada", "Fantome", 2016, "J-Pop");

    private static readonly Dictionary<string, DateTime> Added = new()
    {
        [Old.AlbumKey] = Now.AddDays(-400),
        [New.AlbumKey] = Now.AddDays(-2),
        [Mid.AlbumKey] = Now.AddDays(-40),
    };

    private static readonly Dictionary<string, TrackPlayStats> Stats = new(StringComparer.OrdinalIgnoreCase)
    {
        [Old.Path] = new(10, Now.AddDays(-100)),
        [Mid.Path] = new(3, Now.AddDays(-1)),
    };

    private static readonly Dictionary<string, SongRating> Ratings = new(StringComparer.OrdinalIgnoreCase)
    {
        [Old.Path] = new(Now.AddDays(-9), 0),
        [New.Path] = new(Now.AddDays(-3), 4),
        [Mid.Path] = new(null, 5),
    };

    [Fact]
    public void LikedAndRated()
    {
        Assert.Equal([New, Old], Evaluate(new AutoPlaylistRule { IsLikedOnly = true, Order = AutoPlaylistOrder.RecentlyLiked }));
        Assert.Equal([Mid, New], Evaluate(new AutoPlaylistRule { LeastStars = 4, Order = AutoPlaylistOrder.TopRated }));
        Assert.Equal([Mid], Evaluate(new AutoPlaylistRule { LeastStars = 5 }));
    }

    [Fact]
    public void FollowsRatings_OnlyWhenThatWouldNotShuffleThePlaylist()
    {
        Assert.True(AutoPlaylist.FollowsRatings(new AutoPlaylistRule { IsLikedOnly = true }));
        Assert.False(AutoPlaylist.FollowsRatings(new AutoPlaylistRule()));
        Assert.False(AutoPlaylist.FollowsRatings(new AutoPlaylistRule { IsLikedOnly = true, Order = AutoPlaylistOrder.Mix }));
    }

    [Fact]
    public void EmptyRule_TakesEverythingNewestFirst() =>
        Assert.Equal([New, Mid, Old], Evaluate(new AutoPlaylistRule()));

    [Fact]
    public void AddedWithin() => Assert.Equal([New], Evaluate(new AutoPlaylistRule { AddedWithinDays = 30 }));

    [Fact]
    public void YearRange_ExcludesUnknownYearsFromAnUpperBound() =>
        Assert.Equal([Mid, Old], Evaluate(new AutoPlaylistRule { YearFrom = 1990, YearTo = 2020 }));

    [Fact]
    public void ArtistAndGenreText() =>
        Assert.Equal([Mid], Evaluate(new AutoPlaylistRule { Artist = "uta", Genre = "pop" }));

    [Fact]
    public void PlayHistory()
    {
        Assert.Equal([New], Evaluate(new AutoPlaylistRule { Plays = PlayHistoryFilter.NeverPlayed }));
        Assert.Equal([Mid, Old], Evaluate(new AutoPlaylistRule { Plays = PlayHistoryFilter.Played }));
        Assert.Equal([New, Old], Evaluate(new AutoPlaylistRule { Plays = PlayHistoryFilter.NotRecently, NotPlayedForDays = 30 }));
    }

    [Fact]
    public void OrdersAndLimit()
    {
        Assert.Equal([Old, Mid], Evaluate(new AutoPlaylistRule { Order = AutoPlaylistOrder.MostPlayed, Limit = 2 }));
        Assert.Equal([Mid, Old, New], Evaluate(new AutoPlaylistRule { Order = AutoPlaylistOrder.RecentlyPlayed }));
        Assert.Equal([New, Old, Mid], Evaluate(new AutoPlaylistRule { Order = AutoPlaylistOrder.Artist }));
        Assert.Equal(3, Evaluate(new AutoPlaylistRule { Order = AutoPlaylistOrder.Random }).Count);
    }

    [Fact]
    public void Formats_FilterAndOrder()
    {
        var mp3 = Old with { Format = AudioFormats.Mp3 };
        var flac = Mid with { Format = AudioFormats.Flac16 };
        var flac24 = New with { Format = AudioFormats.Flac24 };
        var unknown = Old with { Path = "unknown" };
        IReadOnlyList<Track> Find(AutoPlaylistRule rule) =>
            AutoPlaylist.Evaluate(rule, [unknown, mp3, flac, flac24], new AutoPlaylistFacts { NowUtc = Now }, new Random(1));

        Assert.Equal([mp3], Find(new AutoPlaylistRule { Formats = AudioFormats.Lossy }));
        Assert.Equal([flac24], Find(new AutoPlaylistRule { Formats = AudioFormats.Flac24 }));
        Assert.Equal([flac24, flac], Find(new AutoPlaylistRule { Formats = AudioFormats.Flac, Order = AutoPlaylistOrder.Format }));
        Assert.Equal([flac24, flac, mp3, unknown], Find(new AutoPlaylistRule { Order = AutoPlaylistOrder.Format }));
    }

    private static IReadOnlyList<Track> Evaluate(AutoPlaylistRule rule) =>
        AutoPlaylist.Evaluate(
            rule,
            [Old, New, Mid],
            new AutoPlaylistFacts { NowUtc = Now, AlbumAddedUtc = Added, Stats = Stats, Ratings = Ratings },
            new Random(1));

    private static Track Song(string name, string artist, string album, int year, string genre) =>
        TestTracks.Create($@"C:\M\{name}.flac") with { Artist = artist, AlbumArtist = artist, Album = album, Year = year, Genre = genre };
}
