using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class ToListenServiceTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly InMemoryToListen _store = new();
    private readonly InMemoryLibraryRepository _library = new();
    private readonly PlaybackService _playback;
    private readonly ToListenService _toListen;

    public ToListenServiceTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _toListen = new ToListenService(_store, _library, _playback, NullLogger<ToListenService>.Instance);
    }

    public void Dispose()
    {
        _toListen.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task Save_OneSongOfEachAlbum_SavesTheWholeAlbums()
    {
        var one = AddAlbum("One", "a", "b");
        var two = AddAlbum("Two", "c");
        AddAlbum("Three", "d");

        await _toListen.SaveAlbumsAsync([one[1], two[0]]);

        Assert.Equal(["a", "b", "c"], _store.GetSongs().Keys.Order());
        Assert.Equal(new[] { one[0].AlbumKey, two[0].AlbumKey }.Order(), (await _toListen.GetAlbumsAsync()).Keys.Order());
    }

    [Fact]
    public async Task Remove_TakesTheWholeAlbumOff()
    {
        var one = AddAlbum("One", "a", "b");
        var two = AddAlbum("Two", "c");
        await _toListen.SaveAlbumsAsync([one[0], two[0]]);

        await _toListen.RemoveAlbumsAsync([one[1]]);

        Assert.Equal(["c"], _store.GetSongs().Keys);
    }

    [Fact]
    public async Task Album_CountsAsPlayedAfterItsLastSong_AndStays()
    {
        var album = AddAlbum("One", "a", "b");
        await _toListen.SaveAlbumsAsync(album);

        await PlayToTheEndAsync(album[0]);
        Assert.False(Assert.Single(await _toListen.GetAlbumsAsync()).Value);

        await PlayToTheEndAsync(album[1]);
        Assert.True(Assert.Single(await _toListen.GetAlbumsAsync()).Value);
    }

    [Fact]
    public async Task RemovePlayed_KeepsAlbumsWithSongsStillToHear()
    {
        var played = AddAlbum("Played", "a");
        var half = AddAlbum("Half", "b", "c");
        await _toListen.SaveAlbumsAsync([played[0], half[0]]);
        await PlayToTheEndAsync(played[0]);
        await PlayToTheEndAsync(half[0]);

        await _toListen.RemovePlayedAlbumsAsync(new HashSet<string> { played[0].AlbumKey, half[0].AlbumKey });

        Assert.Equal([(half[0].AlbumKey, false)], (await _toListen.GetAlbumsAsync()).Select(album => (album.Key, album.Value)));
        Assert.True(_store.GetSongs()["b"]);
    }

    [Fact]
    public async Task RemovePlayed_KeepsPlayedAlbumsThatAreNotAmongThoseGiven()
    {
        var shown = AddAlbum("Shown", "a");
        var hidden = AddAlbum("Hidden", "b");
        await _toListen.SaveAlbumsAsync([shown[0], hidden[0]]);
        await PlayToTheEndAsync(shown[0]);
        await PlayToTheEndAsync(hidden[0]);

        await _toListen.RemovePlayedAlbumsAsync(new HashSet<string> { shown[0].AlbumKey });

        Assert.Equal([hidden[0].AlbumKey], (await _toListen.GetAlbumsAsync()).Keys);
    }

    [Fact]
    public async Task PlayedAlbum_SavedAgain_IsStillToHear()
    {
        var album = AddAlbum("One", "a");
        await _toListen.SaveAlbumsAsync(album);
        await PlayToTheEndAsync(album[0]);

        await _toListen.SaveAlbumsAsync(album);

        Assert.False(Assert.Single(await _toListen.GetAlbumsAsync()).Value);
    }

    [Fact]
    public async Task SavedAlbum_Renamed_StaysSaved()
    {
        await _toListen.SaveAlbumsAsync(AddAlbum("One", "a"));

        var renamed = AddAlbum("Other name", "a");

        Assert.Equal([renamed[0].AlbumKey], (await _toListen.GetAlbumsAsync()).Keys);
    }

    private List<Track> AddAlbum(string title, params string[] paths)
    {
        var tracks = TestTracks.Many(paths).Select(track => track with { Album = title }).ToList();
        _library.UpsertTracks(tracks);
        var id = _library.Albums.Count + 1;
        _library.Albums.Add(new AlbumSummary(id, tracks[0].AlbumKey, "Artist", title, 2020, tracks.Count));
        _library.AlbumTracks[id] = tracks;
        return tracks;
    }

    private async Task PlayToTheEndAsync(Track track)
    {
        var marked = new TaskCompletionSource();
        _toListen.Changed += (_, _) => marked.TrySetResult();
        await _playback.PlayAsync([track], 0);
        _engine.SimulateEnd();
        await _playback.HandlePlaybackEndedAsync();
        await marked.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
