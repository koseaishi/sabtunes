using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class SongReplacementTests : IDisposable
{
    private static readonly AutoPlaylistRule Mix = new() { Order = AutoPlaylistOrder.Mix, Limit = 5 };

    private readonly InMemoryLibraryRepository _library = new();
    private readonly SongRatingService _ratings = new(new InMemorySongRatings(), TimeProvider.System);
    private readonly PlaylistService _service;

    public SongReplacementTests()
    {
        var store = new InMemoryPlaylistRepository();
        _service = new PlaylistService(
            store, store, _library, _ratings, new InMemorySongSounds(), InMemorySongTagEdits.CreateService(), TimeProvider.System);
    }

    public void Dispose()
    {
        _service.Dispose();
        _ratings.Dispose();
    }

    [Fact]
    public async Task Replace_InAMix_ChangesOnlyThatPlace()
    {
        _library.UpsertTracks(Enumerable.Range(0, 20).Select(number => Song(number, $"Artist {number}")).ToList());
        var playlist = await _service.CreateAsync(rule: Mix);
        var shown = await _service.GetContentsAsync(playlist);

        var replaced = await ReplaceAsync(playlist, PathAt(shown, 2));

        Assert.Equal(5, replaced.Entries.Select(entry => entry.Track.Path).Distinct().Count());
        Assert.DoesNotContain(PathAt(replaced, 2), shown.Entries.Select(entry => entry.Track.Path));
        Assert.Equal(shown.Entries.Where(entry => entry.Position != 2), replaced.Entries.Where(entry => entry.Position != 2));
        Assert.Equal(1, replaced.RemovedCount);
    }

    [Fact]
    public async Task Replace_TheSongStaysAwayUntilItIsBroughtBack()
    {
        // On another album too.
        _library.UpsertTracks([Song(0, "A"), Song(0, "A") with { Path = "best-of", Album = "Best of" }, Song(1, "B")]);
        var playlist = await _service.CreateAsync(rule: Mix);
        var shown = await _service.GetContentsAsync(playlist);
        Assert.Equal(2, shown.Entries.Count);

        var replaced = await ReplaceAsync(playlist, shown.Entries.Single(entry => entry.Track.Artist == "A").Track.Path);

        Assert.Equal("B", Assert.Single(replaced.Entries).Track.Artist);
        await _service.SetRuleAsync(playlist, Mix with { Limit = 10 });
        Assert.Single((await _service.GetContentsAsync(_service.Playlists[0])).Entries);

        // The mix stays until a new one is made.
        await _service.RestoreRemovedAsync(playlist);
        Assert.Single((await _service.GetContentsAsync(playlist)).Entries);
        await _service.MakeNewMixAsync(playlist);
        Assert.Equal(2, (await _service.GetContentsAsync(playlist)).Entries.Count);
    }

    [Fact]
    public async Task SetRule_ToTheSameRule_KeepsTheSongs()
    {
        var playlist = await _service.CreateAsync(rule: Mix);
        var changes = 0;
        _service.ContentsChanged += (_, _) => changes++;

        Assert.Same(playlist, await _service.SetRuleAsync(playlist, Mix with { }));
        Assert.Equal(0, changes);

        await _service.SetRuleAsync(playlist, Mix with { Limit = 10 });
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task SetRule_ThereAndQuicklyBack_KeepsTheLastRule()
    {
        var playlist = await _service.CreateAsync(rule: Mix);

        var there = _service.SetRuleAsync(playlist, Mix with { Limit = 10 });
        var back = _service.SetRuleAsync(playlist, Mix);
        await Task.WhenAll(there, back);

        Assert.Equal(Mix, _service.Playlists[0].Rule);
    }

    [Fact]
    public async Task Replace_KeepsAnotherSongWithTheSameTitle()
    {
        _library.UpsertTracks([Song(0, "A"), Song(0, "A") with { Path = "other", Duration = TimeSpan.FromMinutes(5) }]);
        var playlist = await _service.CreateAsync(rule: new AutoPlaylistRule { Order = AutoPlaylistOrder.Random, Limit = 1 });
        var shown = await _service.GetContentsAsync(playlist);

        var replaced = await ReplaceAsync(playlist, PathAt(shown, 0));

        Assert.NotEqual(PathAt(shown, 0), PathAt(replaced, 0));
    }

    [Fact]
    public async Task Replace_PrefersAnArtistWhoIsNotThereYet()
    {
        _library.UpsertTracks([.. Enumerable.Range(0, 30).Select(number => Song(number, "Big")), .. Enumerable.Range(30, 5).Select(number => Song(number, $"Small {number}"))]);
        var playlist = await _service.CreateAsync(rule: Mix with { Limit = 3 });
        var shown = await _service.GetContentsAsync(playlist);

        var replaced = await ReplaceAsync(playlist, PathAt(shown, 0));

        Assert.Equal(3, replaced.Entries.Select(entry => entry.Track.Artist).Distinct().Count());
    }

    [Fact]
    public async Task Replace_InASortedPlaylist_MovesTheNextUp()
    {
        _library.UpsertTracks(Enumerable.Range(0, 4).Select(number => Song(number, $"Artist {number}")).ToList());
        var playlist = await _service.CreateAsync(rule: new AutoPlaylistRule { Order = AutoPlaylistOrder.Artist, Limit = 3 });
        var shown = await _service.GetContentsAsync(playlist);

        var replaced = await ReplaceAsync(playlist, PathAt(shown, 0));

        Assert.Equal(["Artist 1", "Artist 2", "Artist 3"], replaced.Entries.Select(entry => entry.Track.Artist));
    }

    [Fact]
    public async Task Replace_WithoutAnotherSong_LeavesOneLess()
    {
        _library.UpsertTracks([Song(0, "A"), Song(1, "B")]);
        var playlist = await _service.CreateAsync(rule: Mix with { Limit = 0 });
        var shown = await _service.GetContentsAsync(playlist);

        var replaced = await ReplaceAsync(playlist, PathAt(shown, 0));

        Assert.Equal(PathAt(shown, 1), PathAt(replaced, 0));
        Assert.Single(replaced.Entries);
    }

    [Fact]
    public async Task Replace_KeepsTheGenreAnAlbumTellsAboutItsOtherSongs()
    {
        _library.UpsertTracks([Song(0, "A") with { Genre = "Shoegaze" }, Song(1, "A")]);
        var playlist = await _service.CreateAsync(rule: Mix with { Genre = "Shoegaze" });
        var shown = await _service.GetContentsAsync(playlist);
        Assert.Equal(2, shown.Entries.Count);

        var replaced = await ReplaceAsync(playlist, "song 0");

        Assert.Equal("song 1", PathAt(replaced, 0));
        Assert.Single((await _service.GetContentsAsync(playlist)).Entries);
    }

    private async Task<PlaylistContents> ReplaceAsync(Playlist playlist, string path)
    {
        await _service.TakeOutAsync(playlist, path);
        return await _service.GetContentsAsync(playlist);
    }

    private static string PathAt(PlaylistContents contents, int place) => contents.Entries[place].Track.Path;

    private static Track Song(int number, string artist) =>
        TestTracks.Create($"song {number}") with { Title = $"Song {number}", Artist = artist, AlbumArtist = artist };
}
