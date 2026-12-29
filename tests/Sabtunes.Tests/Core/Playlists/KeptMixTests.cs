using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

/// <summary>
/// A mix keeps its songs until a new one is made.
/// </summary>
public sealed class KeptMixTests : IDisposable
{
    private static readonly AutoPlaylistRule Mix = new() { Order = AutoPlaylistOrder.Mix, Limit = 10 };

    private readonly InMemoryLibraryRepository _library = new();
    private readonly InMemoryPlaylistRepository _store = new();
    private readonly SongRatingService _ratings = new(new InMemorySongRatings(), TimeProvider.System);
    private readonly PlaylistService _service;

    public KeptMixTests()
    {
        _service = CreateService();
        _library.UpsertTracks(Songs(0, 40));
    }

    public void Dispose()
    {
        _service.Dispose();
        _ratings.Dispose();
    }

    [Theory]
    [InlineData(AutoPlaylistOrder.Mix)]
    [InlineData(AutoPlaylistOrder.Random)]
    public async Task Mix_StaysTheSame_AlsoAfterARestart(AutoPlaylistOrder order)
    {
        var playlist = await _service.CreateAsync(rule: Mix with { Order = order });
        var first = await PathsAsync(_service, playlist);
        Assert.Equal(10, first.Count);

        // New music and plays change nothing.
        _library.UpsertTracks(Songs(40, 40));
        _store.RecordPlay(first[0], DateTime.UtcNow);
        Assert.Equal(first, await PathsAsync(_service, playlist));

        using var restarted = CreateService();
        await restarted.LoadAsync();
        Assert.Equal(first, await PathsAsync(restarted, Assert.Single(restarted.Playlists)));
    }

    [Fact]
    public async Task NewMix_ReadByTwoAtOnce_IsTheSameForBoth()
    {
        var playlist = await _service.CreateAsync(rule: Mix);

        var mixes = await Task.WhenAll(PathsAsync(_service, playlist), PathsAsync(_service, playlist));

        Assert.Equal(mixes[0], mixes[1]);
    }

    [Fact]
    public async Task NewMix_AndAnotherRule_PickOtherSongs()
    {
        var playlist = await _service.CreateAsync(rule: Mix);
        var first = await PathsAsync(_service, playlist);

        await _service.MakeNewMixAsync(playlist);
        var second = await PathsAsync(_service, playlist);
        Assert.NotEqual(first, second);

        playlist = await _service.SetRuleAsync(playlist, Mix with { Limit = 5 });
        Assert.Equal(5, (await PathsAsync(_service, playlist)).Count);
    }

    [Fact]
    public async Task Mix_WithoutAnyMatchYet_FillsOnceThereIsOne()
    {
        var playlist = await _service.CreateAsync(rule: Mix with { Artist = "Late" });
        Assert.Empty(await PathsAsync(_service, playlist));

        _library.UpsertTracks([TestTracks.Create("late") with { Artist = "Late" }]);

        Assert.Equal(["late"], await PathsAsync(_service, playlist));
    }

    [Fact]
    public async Task SeveralSongsTakenOut_AreReplacedInTheirPlaces_AndThatIsKept()
    {
        var playlist = await _service.CreateAsync(rule: Mix);
        var before = await PathsAsync(_service, playlist);

        await Task.WhenAll(_service.TakeOutAsync(playlist, before[2]), _service.TakeOutAsync(playlist, before[5]));
        var after = await PathsAsync(_service, playlist);

        Assert.Equal(10, after.Distinct().Count());
        Assert.Equal([2, 5], Enumerable.Range(0, 10).Where(place => before[place] != after[place]));
        Assert.DoesNotContain(before[2], after);
        Assert.DoesNotContain(before[5], after);
        Assert.Equal(after, await PathsAsync(_service, playlist));
    }

    [Fact]
    public async Task SongTakenOut_WhileAnEarlierOneIsMissing_IsReplacedInItsPlace()
    {
        var playlist = await _service.CreateAsync(rule: Mix);
        await _service.GetContentsAsync(playlist);
        var stored = _store.GetEntryPaths(playlist.Id).ToList();
        stored[0] = "gone";
        _store.SetEntryPaths(playlist.Id, stored);

        await _service.TakeOutAsync(playlist, stored[3]);
        var contents = await _service.GetContentsAsync(playlist);

        Assert.Equal(["gone"], contents.MissingPaths);
        Assert.Equal([3], Enumerable.Range(0, 10).Where(place => stored[place] != _store.GetEntryPaths(playlist.Id)[place]));
    }

    [Fact]
    public async Task NormalPlaylist_CannotBeMadeANewMix()
    {
        var playlist = await _service.CreateAsync();
        await _service.AddAsync(playlist, Songs(0, 2));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MakeNewMixAsync(playlist));

        Assert.Equal(2, _store.GetEntryPaths(playlist.Id).Count);
    }

    [Fact]
    public async Task DeletedMix_ReadLate_StoresNothing()
    {
        var playlist = await _service.CreateAsync(rule: Mix);
        await _service.DeleteAsync(playlist);

        await _service.GetContentsAsync(playlist);

        Assert.Empty(_store.GetEntryPaths(playlist.Id));
    }

    private static async Task<List<string>> PathsAsync(PlaylistService service, Playlist playlist) =>
        (await service.GetContentsAsync(playlist)).Entries.Select(entry => entry.Track.Path).ToList();

    private static List<Track> Songs(int start, int count) => Enumerable.Range(start, count)
        .Select(number => TestTracks.Create($"song {number}") with { Artist = $"Artist {number}", AlbumArtist = $"Artist {number}" })
        .ToList();

    private PlaylistService CreateService() => new(
        _store, _store, _library, _ratings, new InMemorySongSounds(), InMemorySongTagEdits.CreateService(), TimeProvider.System);
}
