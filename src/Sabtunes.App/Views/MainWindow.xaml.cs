using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Sabtunes.App.Services;
using Sabtunes.App.Theming;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.Views;

/// <summary>
/// The main window. Code-behind only wires view concerns; behavior lives in the view models.
/// </summary>
public partial class MainWindow : ChromeWindow
{
    // At least this much of the title bar must be on a screen for a saved position to be used.
    private const double MinimumVisibleTitleBar = 120;

    // How long the album tiles wait for each other when the album panel opens and closes; see GlidingTileListView.
    // Opening pushes the last tiles out of view, closing keeps them all in view. With less waiting it looks as quick.
    private const double OpeningWaitShare = 0.6;
    private const double ClosingWaitShare = 0.3;

    private readonly MainViewModel _viewModel;
    private readonly ThemeStudioLauncher _themeStudio;
    private readonly SystemMediaSession _mediaSession;
    private readonly GridAnchor _gridAnchor;
    private readonly PanelFold _panelFold;

    public MainWindow(
        MainViewModel viewModel,
        ThumbnailImageLoader thumbnailLoader,
        CoverImageLoader coverLoader,
        ThemeStudioLauncher themeStudio,
        SystemMediaSession mediaSession,
        UserSettingsService settings)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(settings);

        InitializeComponent();
        _viewModel = viewModel;
        _themeStudio = themeStudio;
        _mediaSession = mediaSession;
        DataContext = viewModel;
        _gridAnchor = new GridAnchor(AlbumGrid);
        _panelFold = new PanelFold(this, RightPanel, BarSong, BarSongSlot);
        AlbumArt.SetLoader(this, thumbnailLoader);
        CoverArt.SetLoader(this, coverLoader);
        RestorePlacement(settings.Current.Window);

        // handledEventsToo: with IsMoveToPointEnabled the slider handles clicks on its track itself,
        // so ordinary handlers would never see the press that starts a seek.
        SeekBar.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnSeekBarMouseDown), handledEventsToo: true);
        SeekBar.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnSeekBarMouseUp), handledEventsToo: true);
        SeekBar.PreviewMouseMove += OnSeekBarMouseMove;
        SeekBar.LostMouseCapture += OnSeekBarLostMouseCapture;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.AlbumDetails.PropertyChanged += OnAlbumDetailsPropertyChanged;
        _viewModel.AlbumShown += OnAlbumShown;

        SourceInitialized += (_, _) => _mediaSession.Attach(this);
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => _viewModel.InitializeCommand.Execute(null);

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _viewModel.CancelBackgroundWork();
        _viewModel.SaveSession(CapturePlacement());
        _mediaSession.Dispose();
    }

    private void OnOpenThemeStudio(object sender, RoutedEventArgs e) => _themeStudio.Show(this);

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var isTyping = Keyboard.FocusedElement is TextBox;
        switch (e.Key)
        {
            case Key.F when Keyboard.Modifiers == ModifierKeys.Control:
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                break;
            case Key.T when Keyboard.Modifiers == ModifierKeys.Control:
                _themeStudio.Show(this);
                e.Handled = true;
                break;

            // Preview, because lists use Space to select and would swallow it. Text boxes still get their spaces.
            case Key.Space when !isTyping:
                _viewModel.Player.PlayPauseCommand.Execute(null);
                e.Handled = true;
                break;

            // Windows routes media keys to the media session when it is connected; these cover the case it is not.
            case Key.MediaPlayPause when !_mediaSession.IsConnected:
                _viewModel.Player.PlayPauseCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.MediaNextTrack when !_mediaSession.IsConnected:
                _viewModel.Player.NextCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.MediaPreviousTrack when !_mediaSession.IsConnected:
                _viewModel.Player.PreviousCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    // Panel edges: each drag step goes into the theme (see PanelLayoutViewModel).
    private void OnAlbumPanelDragDelta(object sender, DragDeltaEventArgs e) => _viewModel.Layout.ResizeAlbumPanel(e.HorizontalChange);

    private void OnFoldRightPanel(object sender, RoutedEventArgs e) =>
        _panelFold.SlideAway(_viewModel.Layout.FoldRightPanel, (double)FindResource("BarSongWidth"));

    private void OnPanelDragStarted(object sender, DragStartedEventArgs e) => AlbumGrid.IsFollowingDrag = true;

    private void OnRightPanelDragStarted(object sender, DragStartedEventArgs e)
    {
        AlbumGrid.IsFollowingDrag = true;
        _viewModel.Layout.BeginRightPanelResize();
    }

    // Widening stops where the now playing cover stops growing: past that the panel would only add empty space
    // beside it. A panel that is wider already, in a short window, stays as it is.
    private void OnRightPanelDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_viewModel.Layout.IsDraggedToFold(e.HorizontalChange))
        {
            ((Thumb)sender).CancelDrag();
            _panelFold.SlideAway(_viewModel.Layout.FoldRightPanelAfterDrag, ThemeResources.BarSongWidth(_viewModel.Layout.PreviewFoldAfterDrag()));
            return;
        }

        // The change is measured from where the edge was last laid out. Several can arrive before the next layout,
        // so each one replaces what the earlier ones asked for.
        var widening = Math.Min(-e.HorizontalChange, FindRoomForCover());
        _viewModel.Layout.ResizeRightPanel(RightPanelColumn.ActualWidth + widening - RightPanelColumn.Width.Value);
    }

    // How much wider the cover can still get before the height of its row stops it. Worked out rather than tried: a
    // trial would lay out the whole album grid on every mouse move.
    private double FindRoomForCover()
    {
        if (!NowPlayingHero.IsVisible)
        {
            return double.PositiveInfinity;
        }

        var height = NowPlayingRow.ActualHeight + QueueRow.ActualHeight;
        var share = NowPlayingRow.Height.Value / (NowPlayingRow.Height.Value + QueueRow.Height.Value);
        var tallest = Math.Min(height * share, height - QueueRow.MinHeight);
        return Math.Max(0, tallest - NowPlayingHero.FullHeight);
    }

    private void OnQueueDragDelta(object sender, DragDeltaEventArgs e) =>
        _viewModel.Layout.ResizeQueue(QueueRow.ActualHeight - e.VerticalChange, NowPlayingRow.ActualHeight + QueueRow.ActualHeight);

    private void OnPanelDragCompleted(object sender, DragCompletedEventArgs e)
    {
        // The last movement still belongs to the drag, also when it is not laid out yet.
        UpdateLayout();
        AlbumGrid.IsFollowingDrag = false;
        _viewModel.Layout.FinishResize();
    }

    private void RestorePlacement(WindowPlacement? placement)
    {
        if (placement is null)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            return;
        }

        var screen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        var titleBar = new Rect(placement.Left, placement.Top, placement.Width, MinimumVisibleTitleBar);
        titleBar.Intersect(screen);

        // A monitor that was unplugged leaves the saved position off screen: fall back to centred.
        if (titleBar.IsEmpty || titleBar.Width < MinimumVisibleTitleBar)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = placement.Left;
            Top = placement.Top;
        }

        Width = Math.Max(MinWidth, placement.Width);
        Height = Math.Max(MinHeight, placement.Height);
        if (placement.IsMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private WindowPlacement CapturePlacement()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        return new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
    }

    // Brings the selected album fully into view. While the panel is closed this waits for it to open: scrolling now
    // and laying the tiles out again a moment later would move the grid twice.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedAlbum) && _viewModel.SelectedAlbum is { } album
            && _viewModel.AlbumDetails.HasAlbum)
        {
            _gridAnchor.Release();
            Dispatcher.BeginInvoke(() => AlbumGrid.ScrollIntoView(album));
        }
    }

    // The queue's "Show album". ScrollIntoView cannot reach albums far away in a grouped list.
    // While the panel is closed, its opening scrolls the grid; doing it here too would move the grid twice.
    private void OnAlbumShown(object? sender, AlbumTileViewModel album)
    {
        if (_viewModel.AlbumDetails.HasAlbum)
        {
            Dispatcher.BeginInvoke(() => _gridAnchor.Hold(album, _gridAnchor.FindVisibleTop(album) ?? 0));
        }
    }

    // The album panel opening or closing changes the grid's width, which moves every tile to another row. The
    // panel's album keeps its height on screen, so the eye does not lose it.
    private void OnAlbumDetailsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AlbumDetailsViewModel.HasAlbum))
        {
            return;
        }

        AlbumGrid.HurryNextGlide(_viewModel.AlbumDetails.HasAlbum ? OpeningWaitShare : ClosingWaitShare);

        if (_viewModel.AlbumDetails.ShownAlbum is not { } album)
        {
            return;
        }

        // Closing the panel of an album that was scrolled away leaves the grid where it is.
        var top = _gridAnchor.FindVisibleTop(album);
        if (top is null && !_viewModel.AlbumDetails.HasAlbum)
        {
            return;
        }

        // Normal priority runs before the next frame is drawn, and after the panel's bindings have updated.
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => _gridAnchor.Hold(album, top ?? 0));
    }

    // "Add to playlist" submenu: adds what is selected in the list the menu was opened on.
    private void OnAddToPlaylistClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: PlaylistItemViewModel playlist } item && PickedItems(item) is { Length: > 0 } items)
        {
            _viewModel.Playlists.AddToPlaylistCommand.Execute(new PlaylistAddition(playlist, items));
        }
    }

    private void OnNewPlaylistFromSelection(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && PickedItems(item) is { Length: > 0 } items)
        {
            _viewModel.Playlists.AddToPlaylistCommand.Execute(new PlaylistAddition(null, items));
        }
    }

    // The selected items of the list whose context menu holds this menu item, in display order.
    private static object[]? PickedItems(MenuItem item)
    {
        DependencyObject? node = item;
        while (node is not null and not System.Windows.Controls.ContextMenu)
        {
            node = ItemsControl.ItemsControlFromItemContainer(node) ?? LogicalTreeHelper.GetParent(node);
        }

        return node is System.Windows.Controls.ContextMenu { PlacementTarget: ListBox list }
            ? list.Items.Cast<object>().Where(list.SelectedItems.Contains).ToArray()
            : null;
    }

    private void OnSidebarMoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } button)
        {
            menu.DataContext = button.DataContext;
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    private void OnSidebarDragDelta(object sender, DragDeltaEventArgs e) => _viewModel.Layout.ResizeSidebar(e.HorizontalChange);

    // The inline rename box takes the keyboard as soon as it appears, with the old name selected.
    private void OnRenameBoxVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox { IsVisible: true } box)
        {
            Dispatcher.BeginInvoke(() =>
            {
                box.Focus();
                box.SelectAll();
            });
        }
    }

    // Clicking elsewhere keeps the typed name, as in Explorer.
    private void OnRenameBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: PlaylistItemViewModel item })
        {
            _viewModel.Playlists.CommitRenameCommand.Execute(item);
        }
    }

    // While the seek bar is held, playback position updates must not move it; the seek happens on release.
    private void OnSeekBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        _viewModel.Player.BeginSeek();

        // Capture so the release reaches us even off the bar. Grabbing the thumb takes the capture over.
        SeekBar.CaptureMouse();
    }

    // Dragging after clicking the track (not the thumb) keeps scrubbing.
    private void OnSeekBarMouseMove(object sender, MouseEventArgs e)
    {
        if (!SeekBar.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed
            || SeekBar.Template.FindName("PART_Track", SeekBar) is not Track track)
        {
            return;
        }

        SeekBar.Value = track.ValueFromPoint(e.GetPosition(track));
    }

    private void OnSeekBarMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (SeekBar.IsMouseCaptured)
        {
            SeekBar.ReleaseMouseCapture();
        }

        _viewModel.Player.CommitSeek();
    }

    // Capture lost without a release (e.g. Alt+Tab mid-drag): finish the seek rather than freeze the bar.
    private void OnSeekBarLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (Mouse.LeftButton == MouseButtonState.Released)
        {
            _viewModel.Player.CommitSeek();
        }
    }
}
