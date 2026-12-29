using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.App.Messages;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class QueueViewModelTests : IDisposable
{
    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _playback;
    private readonly StrongReferenceMessenger _messenger = new();
    private readonly RecordingShell _shell = new();
    private readonly PlaylistService _playlists;
    private readonly QueueViewModel _queue;

    public QueueViewModelTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        var store = new InMemoryPlaylistRepository();
        var library = new InMemoryLibraryRepository();
        _playlists = new PlaylistService(store, store, library, new SongRatingService(new InMemorySongRatings(), TimeProvider.System), new InMemorySongSounds(), InMemorySongTagEdits.CreateService(), TimeProvider.System);
        _queue = new QueueViewModel(_playback, _messenger, _shell, new TrackResolver(library, _playlists, TestViewMenu.CreateViews()), new FakeThumbnailStore());
    }

    public void Dispose()
    {
        _queue.Dispose();
        _playlists.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task PlayRowsNext_MovesTheSelectionInListOrder()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b", "c", "d"), 0);

        // SelectedItems come in click order; the move keeps the list order.
        await _queue.PlayRowsNextCommand.ExecuteAsync(new List<object> { _queue.Rows[3], _queue.Rows[2] });

        Assert.Equal(["a", "c", "d", "b"], Paths());
    }

    [Fact]
    public async Task RemoveRow_RemovesEverySelectedRowButNotThePlayingOne()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b", "c"), 0);

        await _queue.RemoveRowCommand.ExecuteAsync(new List<object> { _queue.Rows[0], _queue.Rows[2] });

        Assert.Equal(["a", "b"], Paths());
    }

    [Fact]
    public async Task PlayRow_SingleRowFromDoubleClick()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _queue.PlayRowCommand.ExecuteAsync(_queue.Rows[1]);

        Assert.Equal("b", _playback.CurrentTrack?.Path);
    }

    [Fact]
    public async Task ShowAlbum_SendsTheTracksAlbumKey()
    {
        await _playback.PlayAsync(TestTracks.Many("a"), 0);
        ShowAlbumMessage? received = null;
        _messenger.Register<ShowAlbumMessage>(this, (_, message) => received = message);

        _queue.ShowAlbumCommand.Execute(new List<object> { _queue.Rows[0] });

        Assert.Equal(_queue.Rows[0].Item.Track.AlbumKey, received?.AlbumKey);
    }

    [Fact]
    public async Task OpenFolder_ShowsTheFirstSelectedTrack()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);

        _queue.OpenFolderCommand.Execute(new List<object> { _queue.Rows[1], _queue.Rows[0] });

        Assert.Equal(["a"], _shell.Shown);
    }

    [Fact]
    public async Task Drop_SongsAreInserted_QueueRowsMove()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _queue.DropCommand.ExecuteAsync(new ItemsDrop([new TrackRowViewModel(TestTracks.Create("x"), 0, showDisc: false)], 1));
        await _queue.DropCommand.ExecuteAsync(new ItemsDrop([_queue.Rows[2]], 1));

        Assert.Equal(["a", "b", "x"], Paths());
    }

    [Fact]
    public async Task Rows_AlbumPlayedFromTheMiddle_StartAtThePlayingTrack()
    {
        var shown = new List<string>();
        _playback.QueueChanged += (_, _) => shown.AddRange(Paths());

        await _playback.PlayAsync(TestTracks.Many("a", "b", "c", "d"), 2);
        Assert.Equal(["c", "d"], Paths());
        Assert.Equal(["c", "d"], shown);
        Assert.StartsWith("2 tracks", _queue.Summary, StringComparison.Ordinal);

        await _playback.PreviousAsync();
        Assert.Equal(["b", "c", "d"], Paths());
        Assert.Equal("b", _queue.CurrentRow?.Item.Track.Path);
        Assert.DoesNotContain(_queue.Rows, row => row.IsPlayed);
    }

    [Fact]
    public async Task Drop_TracksWerePassedOver_LandsWhereItWasDropped()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b", "c", "d"), 2);

        await _queue.DropCommand.ExecuteAsync(new ItemsDrop([new TrackRowViewModel(TestTracks.Create("x"), 0, showDisc: false)], 1));

        Assert.Equal(["c", "x", "d"], Paths());
        Assert.Equal(["a", "b", "c", "x", "d"], _playback.Queue.Select(item => item.Track.Path));
    }

    private List<string> Paths() => _queue.Rows.Select(row => row.Item.Track.Path).ToList();
}
