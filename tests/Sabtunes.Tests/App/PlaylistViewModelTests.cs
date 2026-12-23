using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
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
    private readonly PlaylistViewModel _view;
    private readonly PlaylistsViewModel _sidebar;
    private readonly RecordingPlaylistFiles _files = new();

    public PlaylistViewModelTests()
    {
        var factory = new SqliteConnectionFactory(new StoragePaths(_directory.Path));
        _library = new LibraryRepository(factory);
        _library.Initialize();
        _library.UpsertTracks(TestTracks.Many(@"C:\M\a.flac", @"C:\M\b.flac", @"C:\M\c.flac", @"C:\M\d.flac"));
        _store = new PlaylistRepository(factory);
        _service = new PlaylistService(_store, _store, _library, TimeProvider.System);
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        var resolver = new TrackResolver(_library, _service);
        _view = new PlaylistViewModel(_service, _playback, resolver, new RecordingShell(), NullLogger<PlaylistViewModel>.Instance);
        _sidebar = new PlaylistsViewModel(_service, _playback, resolver, _files, _view, NullLogger<PlaylistsViewModel>.Instance);
    }

    public void Dispose()
    {
        _sidebar.Dispose();
        _view.Dispose();
        _playback.Dispose();
        _engine.Dispose();
        _service.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task NewPlaylistFromSelection_AddsTheSongsAndAsksForAName()
    {
        await _sidebar.LoadAsync();

        await _sidebar.AddToPlaylistCommand.ExecuteAsync(new PlaylistAddition(null, [Row("b"), Row("a")]));

        var item = Assert.Single(_sidebar.Items);
        Assert.True(item.IsRenaming);
        Assert.Equal(PlaylistService.NewPlaylistName, item.EditName);
        Assert.Equal([@"C:\M\b.flac", @"C:\M\a.flac"], await PathsOf(item.Playlist));
    }

    [Fact]
    public async Task Rename_CommitsOnceAndKeepsTheSelection()
    {
        await _sidebar.LoadAsync();
        await _sidebar.NewPlaylistCommand.ExecuteAsync(null);
        var item = _sidebar.SelectedItem!;

        item.EditName = "  Road trip ";
        await _sidebar.CommitRenameCommand.ExecuteAsync(item);
        await _sidebar.CommitRenameCommand.ExecuteAsync(item);

        Assert.Equal("Road trip", item.Name);
        Assert.Same(item, _sidebar.SelectedItem);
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
        await _sidebar.LoadAsync();
        await _sidebar.NewAutoPlaylistCommand.ExecuteAsync(null);

        Assert.True(_view.IsAuto);
        Assert.True(_view.IsEditingRule);
        Assert.False(_view.DropCommand.CanExecute(new ItemsDrop([Row("a")], 0)));
        Assert.False(_view.RemoveCommand.CanExecute(null));
    }

    [Fact]
    public async Task SidebarDrop_SongsGoIntoTheRow_PlaylistsMove()
    {
        await _sidebar.LoadAsync();
        var first = await _service.CreateAsync("First");
        await _service.CreateAsync("Second");
        var auto = await _service.CreateAsync("Auto", new AutoPlaylistRule());

        Assert.False(_sidebar.DropCommand.CanExecute(new ItemsDrop([Row("a")], 2, _sidebar.Items[2])));
        Assert.False(_sidebar.DropCommand.CanExecute(new ItemsDrop([Row("a")], 0)));

        await _sidebar.DropCommand.ExecuteAsync(new ItemsDrop([Row("a")], 0, _sidebar.Items[0]));
        await _sidebar.DropCommand.ExecuteAsync(new ItemsDrop([_sidebar.Items[2]], 0));

        Assert.Equal([@"C:\M\a.flac"], await PathsOf(first));
        Assert.Equal(["Auto", "First", "Second"], _sidebar.Items.Select(item => item.Name));
        Assert.Equal(["First", "Second"], _sidebar.ManualItems.Select(item => item.Name));
        Assert.Equal(auto.Id, _sidebar.Items[0].Playlist.Id);
    }

    [Fact]
    public async Task ImportAndExport_RoundTripThroughM3u8()
    {
        await _sidebar.LoadAsync();
        _files.Imports["D:\\Lists\\Mix.m3u8"] = "#EXTM3U\r\nC:\\M\\c.flac\r\nC:\\M\\a.flac\r\n";

        await _sidebar.ImportCommand.ExecuteAsync(null);
        var item = Assert.Single(_sidebar.Items);
        await _sidebar.ExportCommand.ExecuteAsync(item);

        Assert.Equal("Mix", item.Name);
        Assert.Same(item, _sidebar.SelectedItem);
        Assert.Equal([@"C:\M\c.flac", @"C:\M\a.flac"], M3uFormat.Parse(_files.Written.Single().Value, @"C:\"));
    }

    [Fact]
    public async Task DeletingTheOpenPlaylist_ShowsTheLibrary()
    {
        await OpenPlaylistAsync("a");
        var item = _sidebar.SelectedItem!;

        await _sidebar.ConfirmDeleteCommand.ExecuteAsync(item);

        Assert.True(_sidebar.IsLibraryShown);
        Assert.Empty(_sidebar.Items);
        Assert.Null(_view.Playlist);
    }

    private static TrackRowViewModel Row(string name) =>
        new(TestTracks.Create($@"C:\M\{name}.flac"), 0, showDisc: false);

    private async Task<Playlist> OpenPlaylistAsync(params string[] names)
    {
        await _sidebar.LoadAsync();
        var playlist = await _service.CreateAsync("Mine");
        await _service.AddAsync(playlist, names.Select(name => TestTracks.Create($@"C:\M\{name}.flac")).ToList());
        _sidebar.SelectedItem = _sidebar.Items.Single(item => item.Playlist.Id == playlist.Id);
        await WaitForRowsAsync(names.Count(name => name != "gone"));
        return playlist;
    }

    // Opening a playlist loads it in the background, as the window does.
    private async Task WaitForRowsAsync(int count)
    {
        for (var attempt = 0; attempt < 200 && _view.Rows.Count != count; attempt++)
        {
            await Task.Delay(10);
        }

        Assert.Equal(count, _view.Rows.Count);
    }

    // The stored entries, including ones whose files are not in the library.
    private Task<IReadOnlyList<string>> PathsOf(Playlist playlist) => Task.Run(() => _store.GetEntryPaths(playlist.Id));

    private sealed class RecordingPlaylistFiles : IPlaylistFiles
    {
        public Dictionary<string, string> Imports { get; } = [];

        public Dictionary<string, string> Written { get; } = [];

        public IReadOnlyList<string> PickFilesToImport() => Imports.Keys.ToList();

        public string? PickExportPath(string suggestedName) => $@"D:\Out\{suggestedName}.m3u8";

        public Task<string> ReadAsync(string path) => Task.FromResult(Imports[path]);

        public Task WriteAsync(string path, string content)
        {
            Written[path] = content;
            return Task.CompletedTask;
        }
    }
}
