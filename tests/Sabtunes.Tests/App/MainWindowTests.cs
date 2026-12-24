using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Controls;
using Sabtunes.App.Hosting;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Infrastructure;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// Opens the real main window off screen on a small made-up library: its menus, group headers and rescans.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class MainWindowTests(WpfApplicationFixture wpf) : IDisposable
{
    private const string MusicFolder = @"C:\M";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly TemporaryDirectory _directory = new();
    private readonly FakeAudioFileSource _files = new();
    private readonly FakeTagReader _tags = new();
    private readonly GatedArtworkReader _artwork = new();
    private readonly WeakReferenceMessenger _messenger = new();
    private PlaylistService? _playlists;

    // Each artist is a group in the grid.
    private Dictionary<string, int> _albumsByArtist = new() { ["Alpha"] = 30, ["Beta"] = 30, ["Gamma"] = 30 };

    public void Dispose()
    {
        _artwork.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public Task Menus_EveryEntryBindsToACommand() => RunAsync((window, _) =>
    {
        ListBox[] lists = [window.AlbumGrid, window.AlbumTrackList, window.PlaylistTrackList, window.QueueList];
        foreach (var list in lists)
        {
            foreach (var item in BuildMenu(list).Items.OfType<MenuItem>())
            {
                var isHandledInCode = item.HasItems || item.ItemsSource is not null || item.Header is "New playlist from these";
                Assert.True(isHandledInCode || item.Command is not null, $"{list.Name}: '{item.Header}' does nothing.");
            }
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task GroupHeader_StaysAtTheTopUntilTheNextGroupPushesIt() => RunAsync((window, _) =>
    {
        var grid = window.AlbumGrid;
        var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
        var first = HeaderOf(grid, "A");
        var headerHeight = first.ActualHeight;
        var groupHeight = ((FrameworkElement)first.TemplatedParent).ActualHeight;
        Assert.True(headerHeight > 0);
        Assert.Equal(0, TopOf(first, grid), 1);

        scroller.ScrollToVerticalOffset(groupHeight / 2);
        OffScreen.Flush(window);
        Assert.Equal(0, TopOf(HeaderOf(grid, "A"), grid), 1);

        // Half a header before the next group: the old header is half pushed out.
        scroller.ScrollToVerticalOffset(groupHeight - (headerHeight / 2));
        OffScreen.Flush(window);
        Assert.Equal(-headerHeight / 2, TopOf(HeaderOf(grid, "A"), grid), 1);
        Assert.Equal(headerHeight / 2, TopOf(HeaderOf(grid, "B"), grid), 1);

        return Task.CompletedTask;
    });

    [Fact]
    public Task GroupHeader_DoesNotCoverAnAlbumBroughtIntoView() => RunAsync((window, _) =>
    {
        var grid = window.AlbumGrid;
        var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
        var headerHeight = HeaderOf(grid, "A").ActualHeight;
        var tile = OffScreen.Descendants<ListViewItem>(grid).First(item => TopOf(item, grid) > headerHeight + 1);
        scroller.ScrollToVerticalOffset(TopOf(tile, grid) + (tile.ActualHeight / 2));
        OffScreen.Flush(window);
        Assert.True(TopOf(tile, grid) < 0);

        grid.ScrollIntoView(tile.DataContext);
        OffScreen.Flush(window);

        Assert.Equal(headerHeight, TopOf(tile, grid), 1);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(0.5, 0.0)]
    [InlineData(0.5, 0.5)]
    [InlineData(1.5, 0.5)]
    [InlineData(1.5, 1.0)]
    [InlineData(1.9, 0.0)]
    public Task AlbumPanel_OpeningAndClosing_MovesTheGridOnceAndKeepsTheAlbumInView(double groupsDown, double heightInView) =>
        RunAsync(async (window, viewModel) =>
        {
            var grid = window.AlbumGrid;
            var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
            var firstHeader = HeaderOf(grid, "A");
            var header = firstHeader.ActualHeight;
            scroller.ScrollToVerticalOffset(((FrameworkElement)firstHeader.TemplatedParent).ActualHeight * groupsDown);
            OffScreen.Flush(window);
            var tiles = OffScreen.Descendants<ListViewItem>(grid)
                .Where(tile => TopOf(tile, grid) > -tile.ActualHeight / 2 && TopOf(tile, grid) < scroller.ViewportHeight - 10)
                .OrderBy(tile => TopOf(tile, grid))
                .ToList();
            var clicked = tiles[(int)((tiles.Count - 1) * heightInView)];
            var album = (AlbumTileViewModel)clicked.DataContext;
            var expectedTop = Math.Clamp(TopOf(clicked, grid), header, scroller.ViewportHeight - clicked.ActualHeight);

            var opening = await RecordFramesAsync(grid, album, () => viewModel.SelectedAlbum = album);
            Assert.True(viewModel.AlbumDetails.HasAlbum);
            Assert.Equal(2, opening.Count);
            Assert.Equal(expectedTop, VisibleTopOf(album, grid), 1);

            var closing = await RecordFramesAsync(grid, album, () => viewModel.CloseAlbumCommand.Execute(null));
            Assert.False(viewModel.AlbumDetails.HasAlbum);
            Assert.Equal(2, closing.Count);
            Assert.Equal(expectedTop, VisibleTopOf(album, grid), 1);
        });

    [Fact]
    public Task AlbumPanel_ClosedAfterSwitchingAlbums_KeepsTheLastAlbumInPlace() => RunAsync(async (window, viewModel) =>
    {
        var grid = window.AlbumGrid;
        var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
        var last = viewModel.Albums[49];
        await RecordFramesAsync(grid, last, () => viewModel.SelectedAlbum = viewModel.Albums[45]);
        await RecordFramesAsync(grid, last, () => viewModel.SelectedAlbum = last);
        var top = VisibleTopOf(last, grid);

        await RecordFramesAsync(grid, last, () => viewModel.CloseAlbumCommand.Execute(null));

        Assert.Equal(top, VisibleTopOf(last, grid), 1);
    });

    [Fact]
    public Task AlbumPanel_ClosedAndOpenedAtOnce_SettlesOnTheNewAlbum() => RunAsync(async (window, viewModel) =>
    {
        var grid = window.AlbumGrid;
        var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
        await RecordFramesAsync(grid, viewModel.Albums[31], () => viewModel.SelectedAlbum = viewModel.Albums[31]);

        await RecordFramesAsync(grid, viewModel.Albums[45], () =>
        {
            viewModel.CloseAlbumCommand.Execute(null);
            viewModel.SelectedAlbum = viewModel.Albums[45];
        });

        // Only runs when the two holds do not keep the grid busy.
        await grid.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle).Task.WaitAsync(Timeout);
        Assert.InRange(VisibleTopOf(viewModel.Albums[45], grid), 1, scroller.ViewportHeight);
    });

    [Fact]
    public Task AlbumPanel_OpenedForAnAlbumOutOfView_ScrollsToIt() => RunAsync(async (window, viewModel) =>
    {
        var scroller = OffScreen.Descendants<ScrollViewer>(window.AlbumGrid).First();
        var album = viewModel.Albums[^5];

        await RecordFramesAsync(window.AlbumGrid, album, () => viewModel.SelectedAlbum = album);

        Assert.InRange(VisibleTopOf(album, window.AlbumGrid), 1, scroller.ViewportHeight);
    });

    [Fact]
    public Task ShowAlbum_WithThePanelOpen_ScrollsToIt() => RunAsync(async (window, viewModel) =>
    {
        await RecordFramesAsync(window.AlbumGrid, viewModel.Albums[0], () => viewModel.SelectedAlbum = viewModel.Albums[0]);
        var album = viewModel.Albums[^5];

        await RecordFramesAsync(window.AlbumGrid, album, () => _messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        Assert.Same(album, viewModel.SelectedAlbum);
        VisibleTopOf(album, window.AlbumGrid);
    });

    [Fact]
    public Task ShowAlbum_WithThePanelClosed_MovesTheGridOnce() => RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[^5];

        var frames = await RecordFramesAsync(window.AlbumGrid, album, () => _messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        Assert.Equal(2, frames.Count);
        VisibleTopOf(album, window.AlbumGrid);
    });

    [Fact]
    public Task ShowAlbum_HiddenByASearch_ClearsTheSearchAndScrollsToIt() => RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[^5];
        viewModel.SearchText = "Alpha";
        await WaitUntilAsync(() => !viewModel.Albums.Contains(album));

        await RecordFramesAsync(window.AlbumGrid, album, () => _messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        Assert.Equal("", viewModel.SearchText);
        VisibleTopOf(album, window.AlbumGrid);
    });

    [Theory]
    [InlineData("M")]
    [InlineData("T")]
    [InlineData("Z")]
    public Task ShowAlbum_OneLargeGroupAndManySmallOnes_ScrollsToIt(string artist)
    {
        _albumsByArtist = Enumerable.Range('A', 26).ToDictionary(letter => ((char)letter).ToString(), letter => letter == 'A' ? 300 : 1);
        return RunAsync(async (window, viewModel) =>
        {
            var album = viewModel.Albums.First(tile => tile.Artist == artist);

            await RecordFramesAsync(window.AlbumGrid, album, () => _messenger.Send(new ShowAlbumMessage(album.Album.Key)));

            VisibleTopOf(album, window.AlbumGrid);
        });
    }

    [Fact]
    public Task RescanAlbum_ReadsOnlyThatAlbumAndRefreshesTheOpenPanel() => RunAsync(async (window, viewModel) =>
    {
        var tile = viewModel.Albums[0];
        viewModel.SelectedAlbum = tile;
        await WaitUntilAsync(() => viewModel.AlbumDetails.Tracks.Count == 1);
        var path = viewModel.AlbumDetails.Tracks[0].Track.Path;
        _tags.Tags[path] = _tags.Tags[path] with { Title = "Corrected title" };
        _tags.ReadPaths.Clear();

        await viewModel.RescanCommand.ExecuteAsync(new List<object> { tile });

        await WaitUntilAsync(() => viewModel.AlbumDetails.Tracks is [{ Track.Title: "Corrected title" }]);
        Assert.Equal([path], _tags.ReadPaths);
        Assert.False(viewModel.IsScanning);
    });

    [Fact]
    public Task RescanAlbum_CancelledWhileUpdatingArtwork_StillRefreshesTheOpenPanel() => RunAsync(async (window, viewModel) =>
    {
        var tile = viewModel.Albums[0];
        viewModel.SelectedAlbum = tile;
        await WaitUntilAsync(() => viewModel.AlbumDetails.Tracks.Count == 1);
        var path = viewModel.AlbumDetails.Tracks[0].Track.Path;
        _tags.Tags[path] = _tags.Tags[path] with { Title = "Corrected title" };

        _artwork.Gate.Reset();
        var rescan = viewModel.RescanCommand.ExecuteAsync(new List<object> { tile });
        try
        {
            await WaitUntilAsync(() => viewModel.AlbumDetails.Tracks is [{ Track.Title: "Corrected title" }]);
            Assert.True(viewModel.IsScanning);
            viewModel.RescanCommand.Cancel();
        }
        finally
        {
            _artwork.Gate.Set();
        }

        await rescan;
        Assert.Equal("Corrected title", viewModel.AlbumDetails.Tracks[0].Track.Title);
    });

    [Fact]
    public Task RescanAlbum_RenamedAlbum_ClosesItsPanel() => RunAsync(async (window, viewModel) =>
    {
        var tile = viewModel.Albums[0];
        viewModel.SelectedAlbum = tile;
        await WaitUntilAsync(() => viewModel.AlbumDetails.Tracks.Count == 1);
        var path = viewModel.AlbumDetails.Tracks[0].Track.Path;
        _tags.Tags[path] = _tags.Tags[path] with { Album = "Renamed" };

        await viewModel.RescanCommand.ExecuteAsync(new List<object> { tile });

        await WaitUntilAsync(() => !viewModel.AlbumDetails.HasAlbum);
        Assert.Contains(viewModel.Albums, album => album.Title == "Renamed");
    });

    [Fact]
    public Task RescanAlbum_NothingSelected_DoesNotScanTheLibrary() => RunAsync(async (window, viewModel) =>
    {
        _files.AddFile(MusicFolder, @"New\1.flac");
        _tags.ReadPaths.Clear();

        await viewModel.RescanCommand.ExecuteAsync(new List<object>());

        Assert.Empty(_tags.ReadPaths);
    });

    [Fact]
    public Task Playlist_ListsItsMissingFiles() => RunAsync(async (window, viewModel) =>
    {
        var service = viewModel.Playlists;
        var view = service.View;
        await service.NewPlaylistCommand.ExecuteAsync(null);
        await _playlists!.AddAsync(view.Playlist!, [TestTracks.Create(@"C:\Old\gone.flac")]);
        await WaitUntilAsync(() => view.HasMissingFiles);

        view.ToggleMissingFilesCommand.Execute(null);
        OffScreen.Flush(window);

        var row = Assert.IsType<MissingFileRow>(Assert.Single(window.MissingFileList.Items));
        Assert.Equal(("gone.flac", @"C:\Old"), (row.FileName, row.Folder));
        Assert.Single(OffScreen.Descendants<ListBoxItem>(window.MissingFileList));

        // The file turns up again: the next scan moves it from the missing files to the songs.
        _files.AddFile(MusicFolder, @"Back\gone.flac");
        await _playlists.AddAsync(view.Playlist!, [TestTracks.Create(@"C:\M\Back\gone.flac")]);
        await WaitUntilAsync(() => view.MissingFiles.Count == 2);
        await viewModel.RescanCommand.ExecuteAsync(null);
        Assert.Single(view.MissingFiles);
        Assert.Single(view.Rows);
    });

    private Task RunAsync(Func<MainWindow, MainViewModel, Task> body) => wpf.RunAsync(async () =>
    {
        using var bindingErrors = BindingErrorListener.Attach();
        await using var services = BuildServices();
        _playlists = services.GetRequiredService<PlaylistService>();
        var viewModel = services.GetRequiredService<MainViewModel>();
        var window = services.GetRequiredService<MainWindow>();
        OffScreen.Show(window);
        try
        {
            var albumCount = _albumsByArtist.Values.Sum();
            await WaitUntilAsync(() => viewModel.Albums.Count == albumCount
                && viewModel.IsInitialized && !viewModel.IsScanning);
            OffScreen.Flush(window);
            await body(window, viewModel);
            OffScreen.Flush(window);
        }
        finally
        {
            window.Close();
        }

        bindingErrors.AssertNone();
    });

    // The app's own wiring, without sound, files or Explorer. The window still registers with the Windows media
    // controls, as it does in the app.
    private ServiceProvider BuildServices()
    {
        AddLibrary();
        var paths = new StoragePaths(_directory.Path);
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSabtunesCore();
        services.AddSabtunesInfrastructure(paths);
        services.AddSabtunesViews();
        services.AddSingleton<IMessenger>(_messenger);
        services.AddSingleton<IAudioEngine>(new FakeAudioEngine());
        services.AddSingleton<IAudioFileSource>(_files);
        services.AddSingleton<ITagReader>(_tags);
        services.AddSingleton<IArtworkReader>(_artwork);
        services.AddSingleton<IShell>(new RecordingShell());
        services.AddSingleton(wpf.Themes);

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<UserSettingsService>()
            .Update(settings => settings with { MusicFolders = [MusicFolder] });
        return provider;
    }

    private void AddLibrary()
    {
        foreach (var (artist, albumCount) in _albumsByArtist)
        {
            for (var number = 1; number <= albumCount; number++)
            {
                var file = _files.AddFile(MusicFolder, $@"{artist} {number:00}\1.flac");
                _tags.Tags[file.Path] = new TrackTags
                {
                    Title = "Song",
                    Artist = artist,
                    AlbumArtist = artist,
                    Album = $"Album {number:00}",
                    TrackNumber = 1,
                };
            }
        }
    }

    // Laid out without opening it: an open menu would appear on the screen and take the mouse.
    private static ContextMenu BuildMenu(ListBox list)
    {
        var menu = list.ContextMenu!;
        menu.PlacementTarget = list;
        menu.DataContext = list.DataContext;
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
        return menu;
    }

    private static StickyHeader HeaderOf(ListBox grid, string group) =>
        OffScreen.Descendants<StickyHeader>(grid).Single(header => header.Content is CollectionViewGroup named && Equals(named.Name, group));

    // Where an element is drawn, measured from the top of the list's visible area.
    private static double TopOf(FrameworkElement element, ListBox list) =>
        element.TranslatePoint(default, OffScreen.Descendants<ScrollContentPresenter>(list).First()).Y;

    // Asks what is drawn at each place, because tiles that are scrolled out can keep an old position.
    private static double VisibleTopOf(AlbumTileViewModel album, ListBox grid)
    {
        var top = FindVisibleTopOf(album, grid);
        Assert.NotNull(top);
        return top.Value;
    }

    private static double? FindVisibleTopOf(AlbumTileViewModel album, ListBox grid)
    {
        var tile = OffScreen.Descendants<ListViewItem>(grid).SingleOrDefault(item => item.DataContext == album
            && grid.InputHitTest(item.TranslatePoint(new Point(item.ActualWidth / 2, item.ActualHeight / 2), grid)) is DependencyObject hit
            && ItemsControl.ContainerFromElement(grid, hit) == item);
        return tile is null ? null : TopOf(tile, grid);
    }

    // Where the album was and how wide the grid was, at the start and in every frame drawn since, without repeats.
    private static async Task<List<(double Top, double Width)>> RecordFramesAsync(ListBox grid, AlbumTileViewModel album, Action change)
    {
        var settleTime = TimeSpan.FromMilliseconds(300);
        (double Top, double Width) Current() => (Math.Round(FindVisibleTopOf(album, grid) ?? double.NaN), Math.Round(grid.ActualWidth));
        List<(double Top, double Width)> frames = [Current()];
        void Record()
        {
            if (!frames[^1].Equals(Current()))
            {
                frames.Add(Current());
            }
        }

        // The event comes before the frame's layout; the next priority down runs once the frame is drawn.
        void OnRendering(object? sender, EventArgs e) => grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Record);

        CompositionTarget.Rendering += OnRendering;
        try
        {
            change();
            await Task.Delay(settleTime);
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        return frames;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The window did not get there in time.");
            await Task.Delay(10);
        }
    }

    /// <summary>Finds no covers, and holds the artwork pass while its gate is closed.</summary>
    private sealed class GatedArtworkReader : IArtworkReader, IDisposable
    {
        public ManualResetEventSlim Gate { get; } = new(initialState: true);

        public byte[]? ReadCover(string trackPath)
        {
            Gate.Wait(Timeout);
            return null;
        }

        public void Dispose() => Gate.Dispose();
    }
}
