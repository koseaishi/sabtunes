using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Data;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

public sealed class PlaylistRepositoryTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly LibraryRepository _library;
    private readonly PlaylistRepository _playlists;
    private readonly PlaylistService _service;

    public PlaylistRepositoryTests()
    {
        var factory = new SqliteConnectionFactory(new StoragePaths(_directory.Path));
        _library = new LibraryRepository(factory);
        _library.Initialize();
        _playlists = new PlaylistRepository(factory);
        _service = new PlaylistService(_playlists, _playlists, _library, new SongRatingService(new InMemorySongRatings(), TimeProvider.System), new InMemorySongSounds(), InMemorySongTagEdits.CreateService(), TimeProvider.System);
    }

    public void Dispose()
    {
        _service.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public void SetPicture_IsKept_AndCanBeRemoved()
    {
        var playlist = _playlists.Create("Mix", rule: null);

        _playlists.SetPicture(playlist.Id, @"C:\Pictures\mix.png");
        Assert.Equal(@"C:\Pictures\mix.png", Assert.Single(_playlists.GetPlaylists()).PicturePath);

        _playlists.SetPicture(playlist.Id, null);
        Assert.Null(Assert.Single(_playlists.GetPlaylists()).PicturePath);
    }

    [Fact]
    public async Task EditedTags_SongKeepsItsPlaylistPlaysAndRating()
    {
        _library.UpsertTracks(TestTracks.Many("a", "b"));
        var playlist = await _service.CreateAsync("Mine");
        await _service.AddAsync(playlist, TestTracks.Many("b", "a"));
        _playlists.RecordPlay("a", DateTime.UtcNow);
        _playlists.RecordPlay("a", DateTime.UtcNow);
        var ratings = new SongRatingRepository(new SqliteConnectionFactory(new StoragePaths(_directory.Path)));
        var rating = new SongRating(new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Utc), 4);
        ratings.Save(new Dictionary<string, SongRating> { ["a"] = rating });

        _library.UpsertTracks([TestTracks.Create("a") with { Title = "New title", Artist = "Someone else", Album = "Other" }]);

        var contents = await _service.GetContentsAsync(playlist);
        Assert.Equal(["b", "New title"], contents.Entries.Select(entry => entry.Track.Title));
        Assert.Empty(contents.MissingPaths);
        Assert.Equal(2, contents.Stats["a"].PlayCount);
        Assert.Equal(rating, ratings.GetRatings()["a"]);
    }

    [Fact]
    public void CreateRenameDelete_AndRuleRoundTrip()
    {
        var rule = new AutoPlaylistRule { Genre = "Rock", Plays = PlayHistoryFilter.NeverPlayed, Order = AutoPlaylistOrder.Random, Limit = 50 };
        var normal = _playlists.Create("Mine", null);
        var auto = _playlists.Create("Rock", rule);

        _playlists.Rename(normal.Id, "Renamed");

        Assert.Equal([("Renamed", false), ("Rock", true)], _playlists.GetPlaylists().Select(playlist => (playlist.Name, playlist.IsAuto)));
        Assert.Equal(rule, _playlists.GetPlaylists()[1].Rule);

        _playlists.SetEntryPaths(normal.Id, ["a"]);
        _playlists.Delete(normal.Id);
        Assert.Single(_playlists.GetPlaylists());
        Assert.Empty(_playlists.GetEntryPaths(normal.Id));
    }

    [Fact]
    public void EntryPaths_KeepOrderAndDuplicates()
    {
        var playlist = _playlists.Create("Mine", null);

        _playlists.SetEntryPaths(playlist.Id, ["b", "a", "b"]);
        _playlists.SetEntryPaths(playlist.Id, ["c", "b", "a", "b"]);

        Assert.Equal(["c", "b", "a", "b"], _playlists.GetEntryPaths(playlist.Id));
    }

    [Fact]
    public void PlayStats_CountAndKeepTheLatestTime()
    {
        var first = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _playlists.RecordPlay(@"C:\M\a.flac", first);
        _playlists.RecordPlay(@"c:\m\A.FLAC", first.AddDays(1));

        var stats = Assert.Single(_playlists.GetPlayStats());

        Assert.Equal(2, stats.Value.PlayCount);
        Assert.Equal(first.AddDays(1), stats.Value.LastPlayedUtc);
    }

    [Fact]
    public async Task Service_ContentsSkipMissingFilesButKeepPositions()
    {
        _library.UpsertTracks([TestTracks.Create(@"C:\M\01.flac"), TestTracks.Create(@"C:\M\02.flac")]);
        var playlist = await _service.CreateAsync();
        await _service.AddAsync(playlist, [TestTracks.Create(@"C:\M\02.flac"), TestTracks.Create(@"C:\M\gone.flac"), TestTracks.Create(@"C:\M\01.flac")]);

        var contents = await _service.GetContentsAsync(playlist);

        Assert.Equal([(0, @"C:\M\02.flac"), (2, @"C:\M\01.flac")], contents.Entries.Select(entry => (entry.Position, entry.Track.Path)));
        Assert.Equal([@"C:\M\gone.flac"], contents.MissingPaths);
    }

    [Fact]
    public async Task Service_KeepsAMix_UntilItIsDeleted()
    {
        _library.UpsertTracks(Enumerable.Range(0, 20).Select(number => TestTracks.Create($@"C:\M\{number:00}.flac")).ToList());
        var mix = await _service.CreateAsync(rule: new AutoPlaylistRule { Order = AutoPlaylistOrder.Random, Limit = 5 });

        var first = await _service.GetContentsAsync(mix);
        Assert.Equal(5, first.Entries.Count);
        Assert.Equal(first.Entries, (await _service.GetContentsAsync(mix)).Entries);

        // Read once more after it is gone, as a cover being drawn may do. Songs cannot be stored for it any more.
        await _service.DeleteAsync(mix);
        Assert.Equal(5, (await _service.GetContentsAsync(mix)).Entries.Count);
        Assert.Empty(_playlists.GetEntryPaths(mix.Id));
    }

    [Fact]
    public async Task Service_NamesAreMadeUnique()
    {
        await _service.LoadAsync();

        var first = await _service.CreateAsync();
        var second = await _service.CreateAsync();
        var renamed = await _service.RenameAsync(second, "new PLAYLIST");

        Assert.Equal(PlaylistService.NewPlaylistName, first.Name);
        Assert.Equal("New playlist 2", second.Name);
        Assert.Equal("new PLAYLIST 2", renamed.Name);
    }

    [Fact]
    public async Task Service_MoveReordersAndPersists()
    {
        await _service.LoadAsync();
        var a = await _service.CreateAsync("A");
        var b = await _service.CreateAsync("B");
        var c = await _service.CreateAsync("C");

        await _service.MoveAsync([c], 0);
        await _service.MoveAsync([a], 3);

        Assert.Equal(["C", "B", "A"], _service.Playlists.Select(playlist => playlist.Name));
        Assert.Equal(["C", "B", "A"], _playlists.GetPlaylists().Select(playlist => playlist.Name));
        Assert.Equal(b, _service.Playlists[1]);
    }

    [Fact]
    public async Task Service_QuickCreatesGetDifferentNames()
    {
        await _service.LoadAsync();

        var created = await Task.WhenAll(_service.CreateAsync(), _service.CreateAsync(), _service.CreateAsync());

        Assert.Equal(3, created.Select(playlist => playlist.Name).Distinct().Count());
    }

    [Fact]
    public async Task Service_AutoPlaylistsCannotBeEditedByHand()
    {
        var auto = await _service.CreateAsync(rule: new AutoPlaylistRule());

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AddAsync(auto, [TestTracks.Create(@"C:\M\01.flac")]));
    }

    [Fact]
    public async Task Service_AutoPlaylistUsesPlayStats()
    {
        _library.UpsertTracks([TestTracks.Create(@"C:\M\01.flac"), TestTracks.Create(@"C:\M\02.flac")]);
        _library.RebuildAlbums(DateTime.UtcNow);
        _playlists.RecordPlay(@"C:\M\01.flac", DateTime.UtcNow);
        var auto = await _service.CreateAsync(rule: new AutoPlaylistRule { Plays = PlayHistoryFilter.NeverPlayed });

        var contents = await _service.GetContentsAsync(auto);

        Assert.Equal([@"C:\M\02.flac"], contents.Entries.Select(entry => entry.Track.Path));
    }
}
