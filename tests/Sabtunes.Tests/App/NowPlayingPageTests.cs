using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Controls;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.App;

/// <summary>
/// The page with the playing song in the real main window, and the small window.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class NowPlayingPageTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Tab_OpensThePage_AndEveryOtherTabLeavesIt() => _library.RunAsync(async (window, viewModel) =>
    {
        var page = viewModel.Pages.NowPlaying;
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        foreach (var tab in new[] { window.AlbumsTab, window.ArtistsTab, window.ListenLaterTab, window.AlbumsTab })
        {
            window.NowPlayingTab.Command.Execute(null);
            OffScreen.Flush(window);
            Assert.True(window.NowPlayingPage.IsVisible);
            Assert.NotEqual(window.NowPlayingTab.Foreground, tab.Foreground);

            tab.Command.Execute(null);
            await LibraryWindow.WaitUntilAsync(() => !page.IsOpen);
            OffScreen.Flush(window);
            Assert.False(window.NowPlayingPage.IsVisible);
        }
    });

    [Fact]
    public Task Closed_NewWindow_DoesNotTakeTheKeyboard_ButOpeningDoes() => _library.RunAsync((window, viewModel) =>
    {
        Assert.NotSame(window.NowPlayingPage, FocusManager.GetFocusedElement(window));

        viewModel.Pages.NowPlaying.Open();
        OffScreen.Flush(window);

        Assert.Same(window.NowPlayingPage, FocusManager.GetFocusedElement(window));
        return Task.CompletedTask;
    });

    [Fact]
    public Task LibraryPanel_LeadsBackFromThePage() => _library.RunAsync((window, viewModel) =>
    {
        viewModel.Pages.NowPlaying.Open();
        window.ToggleLibraryPanel();
        Assert.False(viewModel.Pages.NowPlaying.IsOpen);
        Assert.True(window.LibraryPanel.IsVisible);

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ArrowInTheBar_OnThePage_BringsTheQueueUpAboveIt_AndDown(bool isPanelShown) => _library.RunAsync(async (window, viewModel) =>
    {
        if (!isPanelShown)
        {
            viewModel.Layout.FoldRightPanel();
        }

        var arrow = window.PageQueueButton;
        OffScreen.Flush(window);
        Assert.False(arrow.IsVisible);
        viewModel.Pages.NowPlaying.Open();
        OffScreen.Flush(window);
        Assert.True(arrow.IsVisible);
        Assert.False(window.QueueList.IsVisible);

        arrow.Command.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => BoundsIn(window, window.QueueList).Bottom <= BoundsIn(window, arrow).Top);
        OffScreen.Flush(window);
        var queue = BoundsIn(window, window.QueueList);
        var button = BoundsIn(window, arrow);
        Assert.InRange(button.Left + (button.Width / 2), queue.Left, queue.Right);
        Assert.InRange(button.Top - queue.Bottom, 0, 40);

        window.ToggleRightPanel();
        await LibraryWindow.WaitUntilAsync(() => !window.QueueList.IsVisible);
        Assert.True(viewModel.Pages.NowPlaying.IsOpen);
    });

    [Fact]
    public Task PinnedPlaylist_AlreadyOpenBehindThePage_LeavesIt() => _library.RunAsync(async (_, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        var playlist = viewModel.Playlists.SelectedItem;
        viewModel.Pages.NowPlaying.Open();

        viewModel.Pins.OpenCommand.Execute(playlist);

        Assert.False(viewModel.Pages.NowPlaying.IsOpen);
        Assert.Same(playlist, viewModel.Playlists.SelectedItem);
    });

    [Fact]
    public Task ListenLater_StillOpening_DoesNotCloseThePageOpenedAfterIt() => _library.RunAsync(async (_, viewModel) =>
    {
        var opening = viewModel.Pages.ShowListenLaterCommand.ExecuteAsync(null);
        viewModel.Pages.NowPlaying.Open();
        await opening;

        Assert.True(viewModel.Pages.NowPlaying.IsOpen);
        Assert.False(viewModel.Pages.IsOnListenLater);
    });

    [Fact]
    public Task Queue_MovesToThePage_AndBack() => _library.RunAsync(async (window, viewModel) =>
    {
        var page = viewModel.Pages.NowPlaying;
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        page.Open();
        OffScreen.Flush(window);
        page.ToggleQueueCommand.Execute(null);
        OffScreen.Flush(window);
        Assert.True(window.NowPlayingPage.SideQueue.IsAncestorOf(window.QueueList));
        Assert.NotEmpty(OffScreen.Descendants<ListBoxItem>(window.QueueList));

        // The keys still find what is selected, in a place with other names around it.
        window.QueueList.SelectedIndex = 0;
        var delete = window.QueueList.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == Key.Delete);
        Assert.Same(window.QueueList.SelectedItems, delete.CommandParameter);

        page.Close();
        OffScreen.Flush(window);
        Assert.True(window.QueuePanel.IsAncestorOf(window.QueueList));
        Assert.True(window.QueueList.IsVisible);
    });

    [Fact]
    public Task Queue_Down_CannotBeReachedByTheKeyboard() => _library.RunAsync(async (window, viewModel) =>
    {
        var page = viewModel.Pages.NowPlaying;
        page.Open();
        OffScreen.Flush(window);
        Assert.False(window.QueueList.IsVisible);

        page.IsQueueUp = true;
        OffScreen.Flush(window);
        Assert.True(window.QueueList.IsVisible);

        page.IsQueueUp = false;
        await LibraryWindow.WaitUntilAsync(() => !window.QueueList.IsVisible);
        Assert.False(window.QueueList.Focus());
    });

    [Fact]
    public Task Queue_ShownAtOnce_HasRowsToGoTo() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        viewModel.Pages.NowPlaying.Open();
        OffScreen.Flush(window);

        viewModel.Pages.NowPlaying.IsQueueUp = true;
        window.NowPlayingPage.SideQueueLayout.ShowAtOnce();
        window.UpdateLayout();

        Assert.NotNull(VisualTreeSearch.FindFirstInView(window.QueueList));
    });

    [Fact]
    public Task AlbumName_InTheQueue_LeavesThePage_WhenTheGridDoesNotShowIt() => _library.RunAsync(async (_, viewModel) =>
    {
        await viewModel.Playlists.NewPlaylistCommand.ExecuteAsync(null);
        viewModel.Pages.NowPlaying.OpenCompact();

        viewModel.PreviewAlbumCommand.Execute(viewModel.Albums[0].Album.Key);

        Assert.False(viewModel.Pages.NowPlaying.IsOpen);
        await LibraryWindow.WaitUntilAsync(() => viewModel.AlbumDetails.HasAlbum);
    });

    [Theory]
    [InlineData(1160, 880, false)]
    [InlineData(1160, 560, false)]
    [InlineData(1160, 560, true)]
    [InlineData(1900, 700, true)]
    public Task CoverAndNames_StayTogetherInTheMiddle(double width, double height, bool isQueueUp) => _library.RunAsync(async (window, viewModel) =>
    {
        window.Width = width;
        window.Height = height;
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        viewModel.Pages.NowPlaying.IsQueueUp = isQueueUp;
        viewModel.Pages.NowPlaying.Open();
        OffScreen.Flush(window);
        AssertInTheMiddle(window.NowPlayingPage.Song);
        var cover = BoundsIn(window.NowPlayingPage, window.NowPlayingPage.Song);
        Assert.Equal(window.NowPlayingPage.ActualWidth / 2, cover.Left + (cover.Width / 2), 1.5);
        Assert.Equal(isQueueUp, window.QueueList.IsVisible);
        Assert.True(!isQueueUp || cover.Right <= BoundsIn(window.NowPlayingPage, window.QueueList).Left);
    });

    [Fact]
    public Task OpenedFiles_InARunningApp_OpenThePage_AndLeaveTheWindowItsSize() => _library.RunAsync(async (window, viewModel) =>
    {
        var before = Bounds(window);
        var files = Channel.CreateUnbounded<IReadOnlyList<string>>();
        files.Writer.TryWrite([viewModel.Albums[0].Title]);
        files.Writer.Complete();
        var shown = 0;

        await _library.Get<FileOpening>().RunAsync(files.Reader, () => shown++);

        Assert.Equal(1, shown);
        Assert.True(viewModel.Pages.NowPlaying.IsOpen);
        Assert.False(viewModel.Pages.NowPlaying.IsCompact);
        Assert.Equal(before, Bounds(window));
    });

    [Fact]
    public Task Search_AmongArtists_LeavesThePage() => _library.RunAsync(async (_, viewModel) =>
    {
        await viewModel.Pages.ShowArtistsCommand.ExecuteAsync(null);
        viewModel.Pages.NowPlaying.Open();

        viewModel.SearchText = "Alpha";

        await LibraryWindow.WaitUntilAsync(() => !viewModel.Pages.NowPlaying.IsOpen);
    });

    [Fact]
    public Task PanelEdge_DraggedOnPastItsEnd_OpensThePage_AndKeepsTheOldWidth() => _library.RunAsync(async (window, viewModel) =>
    {
        window.Width = 1900;
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        OffScreen.Flush(window);
        var width = wpf.Themes.Current.GetValue(ThemeKeys.RightPanelWidth);

        window.RightPanelEdge.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        for (var i = 0; i < 30; i++)
        {
            Drag(window, -60);
        }

        Assert.False(viewModel.Pages.NowPlaying.IsOpen);

        Drag(window, -2000);

        Assert.True(window.NowPlayingPage.IsVisible);
        Assert.Equal(width, wpf.Themes.Current.GetValue(ThemeKeys.RightPanelWidth));
        Assert.Equal(window.MainLayout.ActualWidth, window.NowPlayingPage.ActualWidth, 1);
    });

    [Fact]
    public Task Compact_ShrinksTheWindow_AndGoesBackToWhereItWas() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        OffScreen.Flush(window);
        var before = Bounds(window);

        viewModel.Pages.NowPlaying.OpenCompact();
        OffScreen.Flush(window);

        Assert.True(window.CompactPlayer.IsVisible);
        Assert.False(window.MainLayout.IsVisible);
        Assert.Equal(96, window.ActualHeight);
        Assert.InRange(window.ActualWidth, 260, 340);
        Assert.Equal(0, window.CaptionHeight);
        Assert.Equal(before.Left + (before.Width / 2), window.Left + (window.ActualWidth / 2), 1);

        viewModel.Pages.NowPlaying.LeaveCompactCommand.Execute(null);
        OffScreen.Flush(window);

        Assert.Equal(before, Bounds(window));
        Assert.True(window.NowPlayingPage.IsVisible);
        Assert.False(window.CompactPlayer.IsVisible);
        Assert.True(window.CaptionHeight > 0);
    });

    [Fact]
    public Task Compact_ShowsItsControls_OnlyUnderThePointer() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        viewModel.Pages.NowPlaying.OpenCompact();
        OffScreen.Flush(window);
        var player = window.CompactPlayer;
        Assert.Equal((0, 1), (player.Controls.Opacity, player.Names.Opacity));
        Assert.False(player.Controls.IsHitTestVisible);
        Assert.Equal((viewModel.NowPlaying.Title, "Alpha"), (player.Title.Text, player.Band.Text));
        Assert.True(BoundsIn(player, player.Names).Bottom <= BoundsIn(player, player.SeekBar).Top);

        player.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        await LibraryWindow.WaitUntilAsync(() => player.Controls.Opacity == 1 && player.Names.Opacity == 0);
        Assert.True(player.Controls.IsHitTestVisible);

        player.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
        await LibraryWindow.WaitUntilAsync(() => player.Controls.Opacity == 0 && player.Names.Opacity == 1);
    });

    [Fact]
    public Task Pin_KeepsOnlyTheSmallWindowOnTop_AndIsRemembered() => _library.RunAsync(async (window, viewModel) =>
    {
        var page = viewModel.Pages.NowPlaying;
        page.OpenCompact();
        Assert.False(window.Topmost);

        await page.TogglePinCommand.ExecuteAsync(null);
        Assert.True(window.Topmost);
        Assert.True(new NowPlayingPageViewModel(_library.Get<UserSettingsService>()).IsPinned);

        page.LeaveCompactCommand.Execute(null);
        Assert.False(window.Topmost);
        page.OpenCompact();
        Assert.True(window.Topmost);
    });

    [Fact]
    public Task Pinned_StartedForASong_IsOnTopFromTheStart()
    {
        _library.BeforeWindow = viewModel =>
        {
            viewModel.Pages.NowPlaying.IsPinned = true;
            viewModel.Pages.NowPlaying.OpenCompact();
        };
        return _library.RunAsync((window, _) =>
        {
            Assert.True(window.Topmost);
            Assert.True(window.CompactPlayer.IsVisible);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task Compact_DraggedToTheTopOfTheScreen_DoesNotStayMaximized() => _library.RunAsync((window, viewModel) =>
    {
        viewModel.Pages.NowPlaying.OpenCompact();
        OffScreen.Flush(window);

        window.WindowState = WindowState.Maximized;
        OffScreen.Flush(window);

        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.Equal(96, window.ActualHeight);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Compact_AskedForTheQueue_ShowsItInTheWholeWindow() => _library.RunAsync((window, viewModel) =>
    {
        viewModel.Pages.NowPlaying.OpenCompact();
        OffScreen.Flush(window);

        window.ToggleRightPanel();
        OffScreen.Flush(window);

        Assert.True(window.MainLayout.IsVisible);
        Assert.True(window.QueueList.IsVisible);
        return Task.CompletedTask;
    });

    [Fact]
    public Task AudioPicture_OpenedAndClosed_ThePageEndsAtItAllTheWay() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        viewModel.Pages.NowPlaying.Open();
        OffScreen.Flush(window);
        var room = (FrameworkElement)window.NowPlayingPage.Parent;
        var heights = new List<double>();
        window.NowPlayingPage.SizeChanged += (_, e) => heights.Add(e.NewSize.Height);
        var start = window.NowPlayingPage.ActualHeight;
        var furthestApart = 0d;
        void OnFrame(object? sender, EventArgs e)
        {
            window.UpdateLayout();
            if (window.PictureSlide.IsMoving)
            {
                var gap = window.SoundPicturePanel.TranslatePoint(default, room).Y - BoundsIn(room, window.NowPlayingPage).Bottom;
                furthestApart = Math.Max(furthestApart, Math.Abs(gap));
            }
        }

        CompositionTarget.Rendering += OnFrame;

        foreach (var _ in Enumerable.Range(0, 2))
        {
            viewModel.Player.Sound.TogglePictureCommand.Execute(null);
            Assert.True(window.PictureSlide.IsMoving);
            await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
            OffScreen.Flush(window);
        }

        CompositionTarget.Rendering -= OnFrame;
        Assert.Equal(start, window.NowPlayingPage.ActualHeight);
        Assert.InRange(furthestApart, 0, 1.5);
        Assert.True(heights.Distinct().Count() > 4, "It jumped.");
    });

    [Fact]
    public Task Compact_ArtistClicked_ShowsTheirAlbumsInTheWholeWindow() => _library.RunAsync(async (window, viewModel) =>
    {
        // Their page is already open behind the small window.
        await viewModel.ShowArtistCommand.ExecuteAsync("Alpha");
        viewModel.Pages.NowPlaying.OpenCompact();
        Assert.True(viewModel.ShowArtistCommand.CanExecute("Alpha"));

        await viewModel.ShowArtistCommand.ExecuteAsync("Alpha");

        Assert.True(window.MainLayout.IsVisible);
        Assert.Equal("Alpha", viewModel.Pages.ShownArtist);
    });

    [Fact]
    public Task Placement_Compact_IsStillThatOfTheWholeWindow() => _library.RunAsync((_, _) =>
    {
        var window = new Window { Width = 1300, Height = 800, MinWidth = 1160, MinHeight = 560 };
        var saved = new Sabtunes.Core.Application.Settings.WindowPlacement(40, 30, 1300, 800, IsMaximized: true);
        var placement = new MainWindowPlacement(window, saved);

        // As when a file starts the app: small before it was ever shown.
        placement.Shrink();
        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.Equal(saved, placement.Capture());

        placement.Grow();
        Assert.Equal(WindowState.Maximized, window.WindowState);
        Assert.Equal((1160, 1300), (window.MinWidth, window.Width));
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(-1300, 0, 1500, 880)]
    [InlineData(0, 0, 1160, 560)]
    [InlineData(0, 0, 1500, 2000)]
    [InlineData(100000, 0, 1500, 880)]
    public Task Shrink_NearAnEdge_IsWhollyOnTheScreen(double left, double top, double width, double height) => wpf.RunAsync(() =>
    {
        var window = new Window { MinWidth = 1160, MinHeight = 560 };
        var placement = new MainWindowPlacement(window, new Sabtunes.Core.Application.Settings.WindowPlacement(left, top, width, height, IsMaximized: false));

        placement.Shrink();

        var screen = new Rect(
            SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        Assert.InRange(window.Left, screen.Left, screen.Right - window.Width);
        Assert.InRange(window.Top, screen.Top, Math.Max(screen.Top, screen.Bottom - window.Height));
        return Task.CompletedTask;
    });

    private static void AssertInTheMiddle(CoverAndNames song)
    {
        var parts = Enumerable.Range(0, 2).Select(index => (UIElement)VisualTreeHelper.GetChild(song, index)).Select(part =>
            part.TransformToAncestor(song).TransformBounds(new Rect(part.RenderSize))).ToList();
        var block = Rect.Union(parts[0], parts[1]);
        Assert.Equal(song.ActualWidth / 2, block.Left + (block.Width / 2), 1.5);
        Assert.Equal(song.ActualHeight / 2, block.Top + (block.Height / 2), 1.5);
        Assert.True(parts[0].Width > 60);
        Assert.True(Rect.Intersect(parts[0], parts[1]).IsEmpty);
        Assert.InRange(block.Height, 0, song.ActualHeight + 1);
    }

    private static Rect BoundsIn(Visual room, UIElement element) =>
        element.TransformToAncestor(room).TransformBounds(new Rect(element.RenderSize));

    private static Rect Bounds(Window window) => new(window.Left, window.Top, window.ActualWidth, window.ActualHeight);

    private static void Drag(MainWindow window, double change)
    {
        window.RightPanelEdge.RaiseEvent(new DragDeltaEventArgs(change, 0));
        OffScreen.Flush(window);
    }
}
