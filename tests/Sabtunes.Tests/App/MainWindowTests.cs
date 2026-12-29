using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Sabtunes.App.Controls;
using Sabtunes.App.Messages;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.App;

/// <summary>
/// Opens the real main window off screen on a small made-up library: its panels, group headers and rescans.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class MainWindowTests(WpfApplicationFixture wpf) : IDisposable
{
    // Long enough for the panels to move and the tiles to glide to their places.
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(1300);

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task CancelScanButton_ShowsOnlyDuringAScan_WithoutMovingTheAlbums() => _library.RunAsync((window, viewModel) =>
    {
        var top = window.AlbumGrid.TranslatePoint(default, window).Y;
        Assert.Equal(Visibility.Collapsed, window.CancelScanButton.Visibility);

        viewModel.IsScanning = true;
        OffScreen.Flush(window);

        Assert.Equal(Visibility.Visible, window.CancelScanButton.Visibility);
        Assert.Equal(top, window.AlbumGrid.TranslatePoint(default, window).Y);
        viewModel.IsScanning = false;
        return Task.CompletedTask;
    });

    [Fact]
    public Task PlayerBarButtons_HaveTheSameSpaceOnBothSides() => _library.RunAsync((window, _) =>
    {
        var buttons = (FrameworkElement)window.SoundPictureButton.Parent;
        var volume = VisualTreeSearch.FindDescendants<VolumeMeter>(window).Single();

        var left = buttons.TranslatePoint(default, window).X - volume.TranslatePoint(new Point(volume.ActualWidth, 0), window).X;
        var right = window.PositionTime.TranslatePoint(default, window).X
            - buttons.TranslatePoint(new Point(buttons.ActualWidth, 0), window).X;

        Assert.Equal(left, right, tolerance: 1);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Panels_StartOnAWholePixel() => _library.RunAsync((window, _) =>
    {
        var top = window.RightPanel.TranslatePoint(default, window).Y * VisualTreeHelper.GetDpi(window).DpiScaleY;

        Assert.Equal(Math.Round(top), top, precision: 6);
        return Task.CompletedTask;
    });

    [Fact]
    public Task PanelsSlidingIntoTheBar_StayInsideTheWindowOutline() => _library.RunAsync((window, _) =>
    {
        window.SoundPicturePanel.Visibility = Visibility.Visible;
        OffScreen.Flush(window);
        Assert.Equal(1, window.BorderThickness.Bottom);
        var before = DrawBottomRow(window);

        foreach (var panel in new FrameworkElement[] { window.RightPanel, window.SoundPicturePanel })
        {
            // Far enough to come out below the bar, whose height is less than half of either panel's.
            var slide = panel.RenderTransform;
            panel.RenderTransform = new TranslateTransform(0, panel.ActualHeight / 2);
            OffScreen.Flush(window);

            Assert.Equal(before, DrawBottomRow(window));
            panel.RenderTransform = slide;
        }

        return Task.CompletedTask;
    });

    // The window's lowest row of pixels, which is its outline.
    private static byte[] DrawBottomRow(Window window)
    {
        const double Dpi = 96;
        const int BytesPerPixel = 4;
        var frame = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var picture = new RenderTargetBitmap(
            (int)frame.ActualWidth, (int)frame.ActualHeight, Dpi, Dpi, PixelFormats.Pbgra32);
        picture.Render(frame);

        var row = new byte[picture.PixelWidth * BytesPerPixel];
        picture.CopyPixels(new Int32Rect(0, picture.PixelHeight - 1, picture.PixelWidth, 1), row, row.Length, 0);
        return row;
    }

    [Fact]
    public Task RightPanelEdge_MovesAlongWithThePanel() => _library.RunAsync((window, _) =>
    {
        ((TranslateTransform)window.RightPanel.RenderTransform).Y = 40;

        Assert.Equal(40, window.RightPanelEdge.TranslatePoint(default, (UIElement)window.RightPanelEdge.Parent).Y, 1);
        return Task.CompletedTask;
    });

    [Fact]
    public Task RightPanelEdge_DraggedWider_StopsWhereTheCoverStopsGrowing() => _library.RunAsync(async (window, viewModel) =>
    {
        var width = wpf.Themes.Current.GetValue(ThemeKeys.RightPanelWidth);
        try
        {
            window.Width = 1900;
            window.Height = 1000;
            await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
            wpf.Themes.Set(ThemeKeys.RightPanelWidth, "300");
            OffScreen.Flush(window);
            var before = window.RightPanelColumn.ActualWidth;

            // Two movements before the next layout: the second replaces the first.
            DragRightPanelEdge(window, -10);
            DragRightPanelEdge(window, -12);
            OffScreen.Flush(window);
            Assert.Equal(before + 12, window.RightPanelColumn.ActualWidth, 1);

            // More than one drag, because the caption can take fewer lines as the panel gets wider.
            for (var i = 0; i < 3; i++)
            {
                DragRightPanelEdge(window, -1000);
                OffScreen.Flush(window);
            }

            var hero = window.NowPlayingHero;
            var cover = (FrameworkElement)VisualTreeHelper.GetChild(hero, 0);

            // To within a pixel: the panel's width is whole pixels, the height left for the cover is not.
            Assert.InRange(cover.ActualWidth, hero.ActualWidth - 1, hero.ActualWidth);

            var layouts = 0;
            window.AlbumGrid.SizeChanged += (_, _) => layouts++;
            DragRightPanelEdge(window, -100);
            OffScreen.Flush(window);
            Assert.Equal(0, layouts);
        }
        finally
        {
            wpf.Themes.Set(ThemeKeys.RightPanelWidth, width);
        }
    });

    [Fact]
    public Task GroupHeader_StaysAtTheTopUntilTheNextGroupPushesIt() => _library.RunAsync((window, _) =>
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
    public Task GroupHeader_DoesNotCoverAnAlbumBroughtIntoView() => _library.RunAsync((window, _) =>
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
        _library.RunAsync(async (window, viewModel) =>
        {
            var grid = window.AlbumGrid;
            var scroller = OffScreen.Descendants<ScrollViewer>(grid).First();
            var firstHeader = HeaderOf(grid, "A");
            var header = firstHeader.ActualHeight;
            scroller.ScrollToVerticalOffset(((FrameworkElement)firstHeader.TemplatedParent).ActualHeight * groupsDown);
            OffScreen.Flush(window);

            // At least half in view: where a tile is drawn is told by its center.
            var tiles = OffScreen.Descendants<ListViewItem>(grid)
                .Where(tile => TopOf(tile, grid) + (tile.ActualHeight / 2) is var center && center > 0 && center < scroller.ViewportHeight)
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
    public Task AlbumPanel_ClosedAfterSwitchingAlbums_KeepsTheLastAlbumInPlace() => _library.RunAsync(async (window, viewModel) =>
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
    public Task AlbumPanel_ClosedAndOpenedAtOnce_SettlesOnTheNewAlbum() => _library.RunAsync(async (window, viewModel) =>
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
        await grid.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle).Task.WaitAsync(LibraryWindow.Timeout);
        Assert.InRange(VisibleTopOf(viewModel.Albums[45], grid), 1, scroller.ViewportHeight);
    });

    [Fact]
    public Task AlbumPanel_OpenedForAnAlbumOutOfView_ScrollsToIt() => _library.RunAsync(async (window, viewModel) =>
    {
        var scroller = OffScreen.Descendants<ScrollViewer>(window.AlbumGrid).First();
        var album = viewModel.Albums[^5];

        await RecordFramesAsync(window.AlbumGrid, album, () => viewModel.SelectedAlbum = album);

        Assert.InRange(VisibleTopOf(album, window.AlbumGrid), 1, scroller.ViewportHeight);
    });

    [Fact]
    public Task ShowAlbum_WithThePanelOpen_ScrollsToIt() => _library.RunAsync(async (window, viewModel) =>
    {
        await RecordFramesAsync(window.AlbumGrid, viewModel.Albums[0], () => viewModel.SelectedAlbum = viewModel.Albums[0]);
        var album = viewModel.Albums[^5];

        var frames = await RecordFramesAsync(window.AlbumGrid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        AssertScrolledDown(frames);
        Assert.Same(album, viewModel.SelectedAlbum);
        VisibleTopOf(album, window.AlbumGrid);
    });

    [Fact]
    public Task ShowAlbum_FarAway_ScrollsThereInOneDirection() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[^5];

        var frames = await RecordFramesAsync(window.AlbumGrid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        AssertScrolledDown(frames);
        VisibleTopOf(album, window.AlbumGrid);
    });

    [Fact]
    public Task ShowAlbum_WhileScrollingToAnother_EndsAtTheLast() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[^5];
        await RecordFramesAsync(window.AlbumGrid, viewModel.Albums[0], () => viewModel.SelectedAlbum = viewModel.Albums[0]);
        _library.Messenger.Send(new ShowAlbumMessage(viewModel.Albums[45].Album.Key));
        await Task.Delay(200);

        await RecordFramesAsync(window.AlbumGrid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        VisibleTopOf(album, window.AlbumGrid);
    });

    [Fact]
    public Task ShowAlbum_AgainAfterLeavingThePageOnTheWay_ScrollsToIt() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[^5];
        _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key));
        await Task.Delay(250);
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        await Task.Delay(200);

        await RecordFramesAsync(window.AlbumGrid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        VisibleTopOf(album, window.AlbumGrid);
    });

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(45, false)]
    [InlineData(45, true)]
    public Task ShowAlbum_FromAPlaylist_ScrollsEvenIfItWasInView(int index, bool isPanelOpen) => _library.RunAsync(async (window, viewModel) =>
    {
        var grid = window.AlbumGrid;
        var album = viewModel.Albums[index];
        await RecordFramesAsync(grid, album, () => viewModel.SelectedAlbum = album);
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        if (!isPanelOpen)
        {
            viewModel.CloseAlbumCommand.Execute(null);
        }

        OffScreen.Flush(window);

        var frames = await RecordFramesAsync(grid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        var tops = frames.Skip(1).Select(frame => frame.Top).Where(double.IsFinite).Distinct().ToList();
        Assert.True(tops.Count > 5, $"Seen in only {tops.Count} places.");
        VisibleTopOf(album, grid);
    });

    [Fact]
    public Task ShowAlbum_WheelTurnedOnTheWay_LeavesTheGridToTheUser() => _library.RunAsync(async (window, viewModel) =>
    {
        var scroller = OffScreen.Descendants<ScrollViewer>(window.AlbumGrid).First();
        _library.Messenger.Send(new ShowAlbumMessage(viewModel.Albums[^5].Album.Key));
        await Task.Delay(250);

        window.AlbumGrid.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 0) { RoutedEvent = Mouse.PreviewMouseWheelEvent });
        var offset = scroller.VerticalOffset;
        await Task.Delay(300);

        Assert.Equal(offset, scroller.VerticalOffset, 1);
    });

    [Fact]
    public Task ShowAlbum_HiddenByASearch_ClearsTheSearchAndScrollsToIt() => _library.RunAsync(async (window, viewModel) =>
    {
        var album = viewModel.Albums[^5];
        viewModel.SearchText = "Alpha";
        await LibraryWindow.WaitUntilAsync(() => !viewModel.Albums.Contains(album));

        await RecordFramesAsync(window.AlbumGrid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

        Assert.Equal("", viewModel.SearchText);
        VisibleTopOf(album, window.AlbumGrid);
    });

    [Theory]
    [InlineData("M")]
    [InlineData("T")]
    [InlineData("Z")]
    public Task ShowAlbum_OneLargeGroupAndManySmallOnes_ScrollsToIt(string artist)
    {
        _library.AlbumsByArtist = Enumerable.Range('A', 26).ToDictionary(letter => ((char)letter).ToString(), letter => letter == 'A' ? 300 : 1);
        return _library.RunAsync(async (window, viewModel) =>
        {
            var album = viewModel.Albums.First(tile => tile.Artist == artist);

            await RecordFramesAsync(window.AlbumGrid, album, () => _library.Messenger.Send(new ShowAlbumMessage(album.Album.Key)));

            VisibleTopOf(album, window.AlbumGrid);
        });
    }

    [Fact]
    public Task RescanAlbum_ReadsOnlyThatAlbumAndRefreshesTheOpenPanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var tile = viewModel.Albums[0];
        viewModel.SelectedAlbum = tile;
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.Tracks.Count == 1);
        var path = viewModel.AlbumDetails.Tracks[0].Track.Path;
        _library.Tags.Tags[path] = _library.Tags.Tags[path] with { Title = "Corrected title" };
        _library.Tags.ReadPaths.Clear();

        await viewModel.RescanCommand.ExecuteAsync(new List<object> { tile });

        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.Tracks is [{ Track.Title: "Corrected title" }]);
        Assert.Equal([path], _library.Tags.ReadPaths);
        Assert.False(viewModel.IsScanning);
    });

    [Fact]
    public Task RescanAlbum_CancelledWhileUpdatingArtwork_StillRefreshesTheOpenPanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var tile = viewModel.Albums[0];
        viewModel.SelectedAlbum = tile;
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.Tracks.Count == 1);
        var path = viewModel.AlbumDetails.Tracks[0].Track.Path;
        _library.Tags.Tags[path] = _library.Tags.Tags[path] with { Title = "Corrected title" };

        _library.Artwork.Gate.Reset();
        var rescan = viewModel.RescanCommand.ExecuteAsync(new List<object> { tile });
        try
        {
            await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.Tracks is [{ Track.Title: "Corrected title" }]);
            Assert.True(viewModel.IsScanning);
            viewModel.RescanCommand.Cancel();
        }
        finally
        {
            _library.Artwork.Gate.Set();
        }

        await rescan;
        Assert.Equal("Corrected title", viewModel.AlbumDetails.Tracks[0].Track.Title);
    });

    [Fact]
    public Task RescanAlbum_RenamedAlbum_ClosesItsPanel() => _library.RunAsync(async (window, viewModel) =>
    {
        var tile = viewModel.Albums[0];
        viewModel.SelectedAlbum = tile;
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.Tracks.Count == 1);
        var path = viewModel.AlbumDetails.Tracks[0].Track.Path;
        _library.Tags.Tags[path] = _library.Tags.Tags[path] with { Album = "Renamed" };

        await viewModel.RescanCommand.ExecuteAsync(new List<object> { tile });

        await LibraryWindow.WaitUntilAsync(() => !viewModel.AlbumDetails.HasAlbum);
        Assert.Contains(viewModel.Albums, album => album.Title == "Renamed");
    });

    [Fact]
    public Task RescanAlbum_NothingSelected_DoesNotScanTheLibrary() => _library.RunAsync(async (window, viewModel) =>
    {
        _library.Files.AddFile(LibraryWindow.MusicFolder, @"New\1.flac");
        _library.Tags.ReadPaths.Clear();

        await viewModel.RescanCommand.ExecuteAsync(new List<object>());

        Assert.Empty(_library.Tags.ReadPaths);
    });

    [Fact]
    public Task Playlist_ListsItsMissingFiles() => _library.RunAsync(async (window, viewModel) =>
    {
        var service = viewModel.Playlists;
        var view = service.View;
        await service.NewPlaylistCommand.ExecuteAsync(null);
        await _library.Playlists.AddAsync(view.Playlist!, [TestTracks.Create(@"C:\Old\gone.flac")]);
        await LibraryWindow.WaitUntilAsync(() => view.MissingFiles.HasAny);

        view.MissingFiles.ToggleCommand.Execute(null);
        OffScreen.Flush(window);

        var row = Assert.IsType<MissingFileRow>(Assert.Single(window.MissingFileList.Items));
        Assert.Equal(("gone.flac", @"C:\Old"), (row.FileName, row.Folder));
        Assert.Single(OffScreen.Descendants<ListBoxItem>(window.MissingFileList));

        // The file turns up again: the next scan moves it from the missing files to the songs.
        _library.Files.AddFile(LibraryWindow.MusicFolder, @"Back\gone.flac");
        await _library.Playlists.AddAsync(view.Playlist!, [TestTracks.Create(@"C:\M\Back\gone.flac")]);
        await LibraryWindow.WaitUntilAsync(() => view.MissingFiles.Items.Count == 2);
        await viewModel.RescanCommand.ExecuteAsync(null);
        Assert.Single(view.MissingFiles.Items);
        Assert.Single(view.Rows);
    });

    private static void DragRightPanelEdge(MainWindow window, double change) =>
        window.RightPanelEdge.RaiseEvent(new DragDeltaEventArgs(change, 0));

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

    private static void AssertScrolledDown(List<(double Top, double Width)> frames)
    {
        const int FewestPlaces = 5;
        var tops = frames.Select(frame => frame.Top).Where(double.IsFinite).ToList();
        Assert.True(tops.Count > FewestPlaces, $"Seen in only {tops.Count} places.");
        Assert.Equal(tops.OrderDescending(), tops);
    }

    // Where the layout put a tile, while it may still be drawn elsewhere, on its way there and behind other tiles.
    private static double? FindLaidOutTopOf(AlbumTileViewModel album, ListBox grid)
    {
        var tile = OffScreen.Descendants<ListViewItem>(grid).SingleOrDefault(item => item.DataContext == album
            && (DrawnTiles.IsDrawn(item, grid) || DrawnTiles.IsBesideTheGrid(item, grid)));
        return tile is null ? null : TopOf(tile, grid);
    }

    [Fact]
    public Task SeekBar_LooksLikeTheVolume_ThickAndDarkUnlessSomethingPlays() => _library.RunAsync(async (window, viewModel) =>
    {
        wpf.Themes.Set(ThemeKeys.SeekStyle, nameof(SeekStyle.Line));
        OffScreen.Flush(window);
        var played = OffScreen.Descendants<RepeatButton>(window.SeekBar).First();
        var bar = OffScreen.Descendants<Border>(played).First();
        var volume = OffScreen.Descendants<VolumeMeter>(window).Single();
        Assert.Equal((volume.BarHeight * 2) + volume.BarGap, bar.ActualHeight);
        Assert.Equal(VolumeMeter.ReachOpacity, played.Opacity);

        // Fades, so it is neither at first.
        viewModel.Player.PlayAlbumCommand.Execute(new[] { viewModel.Albums[0] });
        await LibraryWindow.WaitUntilAsync(() => played.Opacity is > VolumeMeter.ReachOpacity and < 1);
        await LibraryWindow.WaitUntilAsync(() => played.Opacity == 1);

        viewModel.Player.PlayPauseCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => played.Opacity == VolumeMeter.ReachOpacity);
    });

    // Where the album was and how wide the grid was, at the start and in every frame drawn since, without repeats.
    private static async Task<List<(double Top, double Width)>> RecordFramesAsync(ListBox grid, AlbumTileViewModel album, Action change)
    {
        (double Top, double Width) Current() => (Math.Round(FindLaidOutTopOf(album, grid) ?? double.NaN), Math.Round(grid.ActualWidth));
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
            await Task.Delay(SettleTime);
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        return frames;
    }
}
