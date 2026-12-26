using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core;

public sealed class PlaylistCoverServiceTests
{
    private static readonly Dictionary<string, TrackPlayStats> NoPlays = [];

    [Fact]
    public void RankAlbums_NothingPlayed_MostSongsFirst_ThenPlaylistOrder()
    {
        var keys = PlaylistCoverService.RankAlbums(CreateContents(["One", "Two", "Three", "Two"], NoPlays));

        Assert.Equal([Key("Two"), Key("One"), Key("Three")], keys);
    }

    [Fact]
    public void RankAlbums_SingleWithMorePlaysThanAWholeAlbum_ComesFirst()
    {
        var albums = Enumerable.Repeat("Album", 9).Append("Single").ToArray();
        var plays = Enumerable.Range(0, 10).ToDictionary(PathOf, position => Played(position == 9 ? 17 : 1));

        Assert.Equal([Key("Single"), Key("Album")], PlaylistCoverService.RankAlbums(CreateContents(albums, plays)));
    }

    [Fact]
    public void RankAlbums_AddsUpTheSongsOfAnAlbum()
    {
        var plays = new Dictionary<string, TrackPlayStats> { [PathOf(0)] = Played(5), [PathOf(1)] = Played(3), [PathOf(2)] = Played(3) };

        Assert.Equal([Key("Album"), Key("Single")], PlaylistCoverService.RankAlbums(CreateContents(["Single", "Album", "Album"], plays)));
    }

    [Fact]
    public void RankAlbums_SongInThePlaylistTwice_CountsItsPlaysOnce()
    {
        var contents = CreateContents(["Other", "Twice"], new() { [PathOf(0)] = Played(5), [PathOf(1)] = Played(3) });
        contents = contents with { Entries = [.. contents.Entries, contents.Entries[1] with { Position = 2 }] };

        Assert.Equal([Key("Other"), Key("Twice")], PlaylistCoverService.RankAlbums(contents));
    }

    [Fact]
    public void FollowsPlays_NotForRandomSongsOrAnOwnPicture()
    {
        var playlist = new Playlist(1, "Mine");

        Assert.True(PlaylistCoverService.FollowsPlays(playlist));
        Assert.True(PlaylistCoverService.FollowsPlays(playlist with { Rule = new AutoPlaylistRule() }));
        Assert.False(PlaylistCoverService.FollowsPlays(playlist with { Rule = new AutoPlaylistRule { Order = AutoPlaylistOrder.Random } }));
        Assert.False(PlaylistCoverService.FollowsPlays(playlist with { PicturePath = @"C:\own.png" }));
    }

    private static PlaylistContents CreateContents(string[] albums, Dictionary<string, TrackPlayStats> plays) => new(
        albums.Select((album, position) => new PlaylistEntry(position, TestTracks.Create(PathOf(position)) with { Album = album })).ToList(),
        [],
        plays);

    private static string PathOf(int position) => $@"C:\M\{position}.flac";

    private static TrackPlayStats Played(int times) => new(times, DateTime.UnixEpoch);

    private static string Key(string album) => AlbumKeys.Create("Artist", album);
}
