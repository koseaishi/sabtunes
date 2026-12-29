using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Ratings;
using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Data;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class PlaylistViewModelTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly FakeAudioEngine _engine = new();
    private readonly LibraryRepository _library;
    private readonly PlaylistRepository _store;
    private readonly PlaylistService _service;
    private readonly PlaybackService _playback;
    private readonly PlaylistShuffle _shuffle;
    private readonly PlaylistViewModel _view;
    private readonly PlaylistsViewModel _panel;
    private readonly RecordingPlaylistFiles _files = new();
    private readonly HeldCovers _covers = new();

    public PlaylistViewModelTests()
    {
        var factory = new SqliteConnectionFactory(new StoragePaths(_directory.Path));
        _library = new LibraryRepository(factory);
        _library.Initialize();
        _library.UpsertTracks(TestTracks.Many(@"C:\M\a.flac", @"C:\M\b.flac", @"C:\M\c.flac", @"C:\M\d.flac"));
        _store = new PlaylistRepository(factory);
        _service = new PlaylistService(_store, _store, _library, new SongRatingService(new InMemorySongRatings(), TimeProvider.System), new InMemorySongSounds(), InMemorySongTagEdits.CreateService(), TimeProvider.System);
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _shuffle = new PlaylistShuffle(_playback, _service);
        var resolver = new TrackResolver(_library, _service, TestViewMenu.CreateViews());
        _view = new PlaylistViewModel(_service, _playback, resolver, new RecordingShell(), new FakeThumbnailStore(), new WeakReferenceMessenger(),
            _shuffle, TestViewMenu.Create(), new PlaylistBannerLoader(new PlaylistCoverService(_service, _covers), new FakeThumbnailStore()), NullLogger<PlaylistViewModel>.Instance);
        _panel = new PlaylistsViewModel(_service, _playback, resolver, _files, new NoPictures(), _view, NullLogger<PlaylistsViewModel>.Instance);
    }

    public void Dispose()
    {
        _panel.Dispose();
        _view.Dispose();
        _shuffle.Dispose();
        _playback.Dispose();
        _engine.Dispose();
        _service.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task Edits_WithACopyFromBeforeAnotherEdit_KeepThatEdit()
    {
        var before = await _service.CreateAsync(rule: new AutoPlaylistRule { AddedWithinDays = 30 });

        await _service.SetPictureAsync(before, @"C:\Pictures\mix.png");
        await _service.RenameAsync(before, "Mix");
        await _service.SetRuleAsync(before, new AutoPlaylistRule { AddedWithinDays = 7 });

        var after = Assert.Single(_service.Playlists);
        Assert.Equal(("Mix", @"C:\Pictures\mix.png", 7), (after.Name, after.PicturePath, after.Rule?.AddedWithinDays));
        Assert.Equal(after, Assert.Single(_store.GetPlaylists()));
    }

    [Fact]
    public async Task NewPlaylistFromSelection_AddsTheSongsAndAsksForAName()
    {
        await _panel.LoadAsync();

        await _panel.AddToPlaylistCommand.ExecuteAsync(new PlaylistAddition(null, [Row("b"), Row("a")]));

        var item = Assert.Single(_panel.Items);
        Assert.True(item.IsRenaming);
        Assert.Equal(PlaylistService.NewPlaylistName, item.EditName);
        Assert.Equal([@"C:\M\b.flac", @"C:\M\a.flac"], await PathsOf(item.Playlist));
    }

    [Fact]
    public async Task Rename_CommitsOnceAndKeepsTheSelection()
    {
        await _panel.LoadAsync();
        await _panel.NewPlaylistCommand.ExecuteAsync(null);
        var item = _panel.SelectedItem!;

        item.EditName = "  Road trip ";
        await _panel.CommitRenameCommand.ExecuteAsync(item);
        await _panel.CommitRenameCommand.ExecuteAsync(item);

        Assert.Equal("Road trip", item.Name);
        Assert.Same(item, _panel.SelectedItem);
        Assert.Equal("Road trip", _view.Title);
    }

    [Fact]
    public async Task Drop_FromElsewhere_InsertsAtTheRow_AndRowsMove()
    {
        var playlist = await OpenPlaylistAsync("a", "b");

        await _view.DropCommand.ExecuteAsync(new ItemsDrop([Row("c")], 1));
        Assert.Equal([@"C:\M\a.flac", @"C:\M\c.flac", @"C:\M\b.flac"], await PathsOf(playlist));

        await WaitForRowsAsync(3);
        await _view.DropCommand.ExecuteAsync(new ItemsDrop([_view.Rows[0]], 3));
        Assert.Equal([@"C:\M\c.flac", @"C:\M\b.flac", @"C:\M\a.flac"], await PathsOf(playlist));
    }

    [Fact]
    public async Task Remove_UsesStoredPositions_SoMissingFilesStayPut()
    {
        var playlist = await OpenPlaylistAsync("a", "gone", "b", "c");

        Assert.Equal(3, _view.Rows.Count);
        await _view.RemoveCommand.ExecuteAsync(new List<object> { _view.Rows[1] });

        Assert.Equal([@"C:\M\a.flac", @"C:\M\gone.flac", @"C:\M\c.flac"], await PathsOf(playlist));
    }

    [Fact]
    public async Task Remove_WithRowsFromBeforeAnEdit_ChangesNothing()
    {
        var playlist = await OpenPlaylistAsync("a", "b", "c");
        var staleRow = _view.Rows[2];

        // A second delete before the list refreshed: its row points at a position that now holds another song.
        await _service.RemoveAsync(playlist, [_view.Rows[0].Entry]);
        await _view.RemoveCommand.ExecuteAsync(new List<object> { staleRow });

        Assert.Equal([@"C:\M\b.flac", @"C:\M\c.flac"], await PathsOf(playlist));
    }

    [Fact]
    public async Task AutoPlaylist_RefusesDropsAndRemoval()
    {
        await _panel.LoadAsync();
        await _panel.NewAutoPlaylistCommand.ExecuteAsync(null);
        Assert.Equal(new AutoPlaylistRule { Order = AutoPlaylistOrder.Mix, Limit = 30 }, _service.Playlists[^1].Rule);

        Assert.True(_view.IsAuto);
        Assert.True(_view.IsEditingRule);
        Assert.False(_view.DropCommand.CanExecute(new ItemsDrop([Row("a")], 0)));
        Assert.False(_view.RemoveCommand.CanExecute(null));
    }

    [Fact]
    public async Task LibraryPanelDrop_SongsGoIntoTheRow_PlaylistsMove()
    {
        await _panel.LoadAsync();
        var first = await _service.CreateAsync("First");
        await _service.CreateAsync("Second");
        var auto = await _service.CreateAsync("Auto", new AutoPlaylistRule());

        Assert.False(_panel.DropCommand.CanExecute(new ItemsDrop([Row("a")], 2, _panel.Items[2])));
        Assert.False(_panel.DropCommand.CanExecute(new ItemsDrop([Row("a")], 0)));

        await _panel.DropCommand.ExecuteAsync(new ItemsDrop([Row("a")], 0, _panel.Items[0]));
        await _panel.DropCommand.ExecuteAsync(new ItemsDrop([_panel.Items[2]], 0));

        Assert.Equal([@"C:\M\a.flac"], await PathsOf(first));
        Assert.Equal(["Auto", "First", "Second"], _panel.Items.Select(item => item.Name));
        Assert.Equal(["First", "Second"], _panel.ManualItems.Select(item => item.Name));
        Assert.Equal(auto.Id, _panel.Items[0].Playlist.Id);
    }

    [Fact]
    public async Task Export_FailsTwice_AsksForAttentionBothTimes()
    {
        await _panel.LoadAsync();
        await _panel.NewPlaylistCommand.ExecuteAsync(null);
        _files.IsDiskFull = true;
        var calls = 0;
        _panel.AttentionNeeded += (_, _) => calls++;

        await _panel.ExportCommand.ExecuteAsync(_panel.Items[0]);
        await _panel.ExportCommand.ExecuteAsync(_panel.Items[0]);

        Assert.Equal(2, calls);
        Assert.NotEmpty(_panel.Notice);
    }

    [Fact]
    public async Task Import_OneFileUnreadable_OpensTheOtherAndKeepsTheNotice()
    {
        await _panel.LoadAsync();
        _files.Imports["D:\\Lists\\Bad.m3u8"] = "";
        _files.Unreadable.Add("D:\\Lists\\Bad.m3u8");
        _files.Imports["D:\\Lists\\Good.m3u8"] = "C:\\M\\a.flac";

        await _panel.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Good", _panel.SelectedItem?.Name);
        Assert.Contains("Bad.m3u8", _panel.Notice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImportAndExport_RoundTripThroughM3u8()
    {
        await _panel.LoadAsync();
        _files.Imports["D:\\Lists\\Mix.m3u8"] = "#EXTM3U\r\nC:\\M\\c.flac\r\nC:\\M\\a.flac\r\n";

        await _panel.ImportCommand.ExecuteAsync(null);
        var item = Assert.Single(_panel.Items);
        await _panel.ExportCommand.ExecuteAsync(item);

        Assert.Equal("Mix", item.Name);
        Assert.Same(item, _panel.SelectedItem);
        Assert.Equal([@"C:\M\c.flac", @"C:\M\a.flac"], M3uFormat.Parse(_files.Written.Single().Value, @"C:\"));
    }

    [Fact]
    public async Task DeletingTheOpenPlaylist_ShowsTheLibrary()
    {
        await OpenPlaylistAsync("a");
        var item = _panel.SelectedItem!;

        await _panel.ConfirmDeleteCommand.ExecuteAsync(item);

        Assert.True(_panel.IsLibraryShown);
        Assert.Empty(_panel.Items);
        Assert.Null(_view.Playlist);
    }

    [Fact]
    public async Task Shuffle_AnotherPlaylistPlays_WaitsForTheNextTimeThisOneIsPlayed()
    {
        await _playback.PlayAllAsync([TestTracks.Create(@"C:\M\d.flac")]);
        await OpenPlaylistAsync("a", "b", "c");

        await _shuffle.ToggleCommand.ExecuteAsync(null);

        Assert.True(_shuffle.IsOn);
        Assert.False(_playback.IsShuffled);
        Assert.Equal(@"C:\M\d.flac", _playback.CurrentTrack?.Path);

        await _view.PlayAllCommand.ExecuteAsync(null);
        Assert.True(_playback.IsShuffled);
        Assert.Equal(3, _playback.Queue.Count);
    }

    [Fact]
    public async Task Shuffle_ThisPlaylistPlays_ChangesThePlayerAndKeepsTheSong()
    {
        await OpenPlaylistAsync("a", "b", "c");
        await _view.PlayAllCommand.ExecuteAsync(null);
        var playing = _playback.CurrentItem;

        await _shuffle.ToggleCommand.ExecuteAsync(null);
        Assert.True(_playback.IsShuffled);
        Assert.Same(playing, _playback.CurrentItem);

        await _shuffle.ToggleCommand.ExecuteAsync(null);
        Assert.False(_playback.IsShuffled);
        Assert.False(_shuffle.IsOn);
    }

    [Fact]
    public async Task Shuffle_PickedAndPlayedFromTheList_Applies()
    {
        await OpenPlaylistAsync("a", "b");
        await _shuffle.ToggleCommand.ExecuteAsync(null);

        await _panel.PlayCommand.ExecuteAsync(_panel.SelectedItem);

        Assert.True(_playback.IsShuffled);
    }

    [Fact]
    public async Task Shuffle_QueueGotAnotherSong_StillChangesThePlayer()
    {
        await OpenPlaylistAsync("a", "b", "c");
        await _view.PlayAllCommand.ExecuteAsync(null);
        await _playback.EnqueueAsync([TestTracks.Create(@"C:\M\d.flac")]);

        await _shuffle.ToggleCommand.ExecuteAsync(null);

        Assert.True(_playback.IsShuffled);
    }

    [Fact]
    public async Task PlayAll_EmptyPlaylist_LeavesThePlayerAndThePickAlone()
    {
        await _playback.PlayAllAsync([TestTracks.Create(@"C:\M\d.flac")]);
        await OpenPlaylistAsync();
        await _shuffle.ToggleCommand.ExecuteAsync(null);

        await _view.PlayAllCommand.ExecuteAsync(null);

        Assert.False(_playback.IsShuffled);
        Assert.True(_shuffle.IsOn);
        Assert.Single(_playback.Queue);
    }

    [Fact]
    public async Task PlayRow_WithAPick_ReplacesTheQueueBeforeAnyFileIsOpen()
    {
        await _playback.PlayAllAsync(TestTracks.Many(@"C:\M\c.flac", @"C:\M\d.flac"));
        await OpenPlaylistAsync("a", "b");
        await _shuffle.ToggleCommand.ExecuteAsync(null);

        var starting = _view.PlayRowCommand.ExecuteAsync(_view.Rows[1]);

        // Another start right after this one has to win, so nothing of this one may still be to come.
        Assert.True(_playback.IsShuffled);
        Assert.Equal([@"C:\M\a.flac", @"C:\M\b.flac"], _playback.Queue.Select(item => item.Track.Path).Order());
        await starting;
        Assert.Equal(@"C:\M\b.flac", _playback.CurrentTrack?.Path);
    }

    [Fact]
    public async Task Open_PlaylistFromBefore_ShowsItsSongsAtOnce()
    {
        var playlist = await OpenPlaylistAsync("a", "b");
        _panel.SelectedItem = null;
        Assert.Empty(_view.Rows);

        var opening = _view.OpenAsync(playlist);

        Assert.Equal(2, _view.Rows.Count);
        var rows = _view.Rows;
        await opening;
        Assert.Same(rows, _view.Rows);
    }

    [Fact]
    public async Task Open_FirstTime_IsNotCalledEmptyBeforeItWasRead()
    {
        await _panel.LoadAsync();
        var playlist = await _service.CreateAsync("Auto", new AutoPlaylistRule { Artist = "nobody" });

        var opening = _view.OpenAsync(playlist);
        Assert.False(_view.IsEmpty);

        await opening;
        Assert.True(_view.IsEmpty);
    }

    [Fact]
    public async Task ReplaceSong_TwoQuickClicks_TakeOutBothSongsAndCanBeUndone()
    {
        await _panel.LoadAsync();
        await _view.OpenAsync(await _service.CreateAsync("Auto", new AutoPlaylistRule { Order = AutoPlaylistOrder.Mix, Limit = 2 }));
        var first = _view.Rows.Select(row => row.Track.Path).ToList();

        await Task.WhenAll(_view.Rows.ToList().Select(row => _view.ReplaceSongCommand.ExecuteAsync(row)));

        await LibraryWindow.WaitUntilAsync(() => !_view.Rows.Any(row => first.Contains(row.Track.Path)));

        Assert.Equal(2, _view.Rows.Count);
        Assert.Empty(_view.Rows.Select(row => row.Track.Path).Intersect(first));
        Assert.Equal("2 songs taken out", _view.RuleEditor.RemovedSummary);

        await _view.RestoreRemovedCommand.ExecuteAsync(null);
        await LibraryWindow.WaitUntilAsync(() => !_view.RuleEditor.HasRemovedSongs);

        Assert.False(_view.RuleEditor.HasRemovedSongs);
    }

    [Fact]
    public async Task ReplaceSong_InASortedPlaylist_ShowsTheNextOne()
    {
        await _panel.LoadAsync();
        await _view.OpenAsync(await _service.CreateAsync("Auto", new AutoPlaylistRule { Order = AutoPlaylistOrder.Artist, Limit = 2 }));
        var before = _view.Rows;

        await _view.ReplaceSongCommand.ExecuteAsync(before[0]);
        await LibraryWindow.WaitUntilAsync(() => _view.Rows != before);

        Assert.Equal(2, _view.Rows.Count);
        Assert.Equal(before[1].Key, _view.Rows[0].Key);
    }

    [Fact]
    public async Task ReloadAfterScan_AutoPlaylist_KeepsAnEditedSong_AndShowsItsNewTags()
    {
        await _panel.LoadAsync();
        await _view.OpenAsync(await _service.CreateAsync("Auto", new AutoPlaylistRule { Artist = "Artist", Order = AutoPlaylistOrder.Random }));
        var before = _view.Rows.Select(row => row.Key).ToList();
        var edited = _view.Rows[1].Track;

        _library.UpsertTracks([edited with { Title = "New title", Artist = "Someone else", AlbumArtist = "Someone else" }]);
        await _view.ReloadAfterScanAsync();

        Assert.Equal(before, _view.Rows.Select(row => row.Key));
        Assert.Equal(("New title", "Someone else"), (_view.Rows[1].Title, _view.Rows[1].Artist));
    }

    [Fact]
    public async Task ReloadAfterScan_WhileTheBannerLoads_StillShowsIt()
    {
        await _panel.LoadAsync();
        using var gate = new ManualResetEventSlim();
        _covers.Pick = () => gate.Wait(LibraryWindow.Timeout) ? [_view.Rows[0].AlbumKey] : [];
        var opening = _view.OpenAsync(await _service.CreateAsync("Auto", new AutoPlaylistRule()));
        await WaitForRowsAsync(4);

        var reloading = _view.ReloadAfterScanAsync();
        gate.Set();
        await Task.WhenAll(opening, reloading);

        Assert.Single(_view.BannerCovers);
    }

    [Fact]
    public async Task DeletedPlaylist_LeavesNoRemovedSongsBehind()
    {
        var playlist = await _service.CreateAsync("Auto", new AutoPlaylistRule());
        await _service.TakeOutAsync(playlist, @"C:\M\a.flac");
        await _service.TakeOutAsync(playlist, @"c:\m\A.flac");
        Assert.Equal([@"C:\M\a.flac"], _store.GetRemovedPaths(playlist.Id));

        await _service.DeleteAsync(playlist);

        Assert.Empty(_store.GetRemovedPaths(playlist.Id));
    }

    private static TrackRowViewModel Row(string name) =>
        new(TestTracks.Create($@"C:\M\{name}.flac"), 0, showDisc: false);

    private async Task<Playlist> OpenPlaylistAsync(params string[] names)
    {
        await _panel.LoadAsync();
        var playlist = await _service.CreateAsync("Mine");
        await _service.AddAsync(playlist, names.Select(name => TestTracks.Create($@"C:\M\{name}.flac")).ToList());
        _panel.SelectedItem = _panel.Items.Single(item => item.Playlist.Id == playlist.Id);
        await WaitForRowsAsync(names.Count(name => name != "gone"));
        return playlist;
    }

    // Opening a playlist loads it in the background, as the window does.
    private async Task WaitForRowsAsync(int count)
    {
        await LibraryWindow.WaitUntilAsync(() => _view.Rows.Count == count);

        Assert.Equal(count, _view.Rows.Count);
    }

    // The stored entries, including ones whose files are not in the library.
    private Task<IReadOnlyList<string>> PathsOf(Playlist playlist) => Task.Run(() => _store.GetEntryPaths(playlist.Id));

    // No covers, unless a test hands them out.
    private sealed class HeldCovers : IPlaylistCoverStore
    {
        public Func<IReadOnlyList<string>> Pick { get; set; } = () => [];

        public string? GetOrCreate(long playlistId, string? ownPicture, IReadOnlyList<string> albumKeys) => null;

        public IReadOnlyList<string> PickAlbums(IReadOnlyList<string> albumKeys, int count) => Pick();

        public void Delete(long playlistId)
        {
        }
    }

    private sealed class NoPictures : ICoverFilePicker
    {
        public string? PickImage(string? startFolder) => null;
    }

    private sealed class RecordingPlaylistFiles : IPlaylistFiles
    {
        public Dictionary<string, string> Imports { get; } = [];

        public HashSet<string> Unreadable { get; } = [];

        public Dictionary<string, string> Written { get; } = [];

        public IReadOnlyList<string> PickFilesToImport() => Imports.Keys.ToList();

        public string? PickExportPath(string suggestedName) => $@"D:\Out\{suggestedName}.m3u8";

        public Task<string> ReadAsync(string path) => Unreadable.Contains(path)
            ? Task.FromException<string>(new IOException("Unreadable"))
            : Task.FromResult(Imports[path]);

        public bool IsDiskFull { get; set; }

        public Task WriteAsync(string path, string content)
        {
            if (IsDiskFull)
            {
                throw new IOException("Disk full");
            }

            Written[path] = content;
            return Task.CompletedTask;
        }
    }
}
