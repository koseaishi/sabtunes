using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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

    private readonly MainViewModel _viewModel;
    private readonly SystemMediaSession _mediaSession;
    private readonly AlbumGridPosition _gridPosition;
    private readonly PanelFold _panelFold;

    public MainWindow(
        MainViewModel viewModel,
        ThumbnailImageLoader thumbnailLoader,
        CoverImageLoader coverLoader,
        SystemMediaSession mediaSession,
        UserSettingsService settings,
        WindowHotkeys hotkeys)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(hotkeys);

        InitializeComponent();
        _viewModel = viewModel;
        _mediaSession = mediaSession;
        DataContext = viewModel;
        _gridPosition = new AlbumGridPosition(AlbumGrid, viewModel);
        AlbumPeek = new AlbumPeek(this, AlbumGrid, viewModel.AlbumDetails);
        _panelFold = new PanelFold(this, RightPanel, BarSong, BarSongSlot);
        _ = new PagePush(this, AlbumPanel, PlaylistPage, PlaylistTrackList);
        PictureSlide = new SoundPictureSlide(
            this, SoundPicturePanel, viewModel.Player.Sound, new SoundPictureSlide.QueueSide(RightPanel, NowPlayingRow, QueueRow, QueuePanel));
        AlbumArt.SetLoader(this, thumbnailLoader);
        CoverArt.SetLoader(this, coverLoader);
        RestorePlacement(settings.Current.Window);

        // handledEventsToo: with IsMoveToPointEnabled the slider handles clicks on its track itself,
        // so ordinary handlers would never see the press that starts a seek.
        SeekBar.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnSeekBarMouseDown), handledEventsToo: true);
        SeekBar.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnSeekBarMouseUp), handledEventsToo: true);
        SeekBar.PreviewMouseMove += OnSeekBarMouseMove;
        SeekBar.LostMouseCapture += OnSeekBarLostMouseCapture;

        PreviewMouseLeftButtonDown += OnPressed;

        _viewModel.Playlists.AttentionNeeded += (_, _) =>
        {
            ShowLibraryPanel();
            LibraryPanel.ShowRenaming();
        };

        SourceInitialized += (_, _) =>
        {
            _mediaSession.Attach(this);
            hotkeys.Attach(this, viewModel);
        };
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    /// <summary>Gets what shows albums in the panel while Shift is held.</summary>
    internal AlbumPeek AlbumPeek { get; }

    /// <summary>Gets what opens and closes the audio picture.</summary>
    internal SoundPictureSlide PictureSlide { get; }

    /// <summary>Folds the now playing and queue panel into the player bar, or brings it back.</summary>
    internal void ToggleRightPanel()
    {
        if (RightPanel.IsVisible)
        {
            FoldRightPanel();
        }
        else
        {
            _viewModel.Layout.UnfoldRightPanelCommand.Execute(null);
        }
    }

    // A click anywhere else unselects what is selected in a list. Each list sees to its own empty space, where a drag draws
    // a box. The album panel belongs to the selected album, and a pinned album is picked by its button.
    private void OnPressed(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        if (!VisualTreeSearch.IsInside(source, AlbumPanel)
            && !(VisualTreeSearch.IsInside(source, PinBar) && source is FrameworkElement { DataContext: AlbumTileViewModel }))
        {
            UnselectIfOutside(AlbumGrid, source);
        }

        UnselectIfOutside(AlbumTrackList, source);
        UnselectIfOutside(PlaylistTrackList, source);
        UnselectIfOutside(PlaylistAlbumGrid, source);
        UnselectIfOutside(QueueList, source);
    }

    private static void UnselectIfOutside(ListBox list, DependencyObject pressed)
    {
        if (list.SelectedItem is not null && !VisualTreeSearch.IsInside(pressed, list))
        {
            DragItems.ClearSelection(list);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => _viewModel.InitializeCommand.Execute(null);

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.Tools.ShowRunningSave())
        {
            e.Cancel = true;
            return;
        }

        _viewModel.CancelBackgroundWork();
        _viewModel.SaveSession(CapturePlacement());
        _mediaSession.Dispose();
    }

    /// <summary>Opens the playlists panel if it is closed.</summary>
    internal void ShowLibraryPanel()
    {
        if (LibraryPanel.Visibility != Visibility.Visible)
        {
            ToggleLibraryPanel();
        }
    }

    /// <summary>Opens or closes the playlists panel. The album looked at stays at its height, though its row changes.</summary>
    internal void ToggleLibraryPanel()
    {
        // Out of a panel that is about to disappear, or the hotkeys would have nowhere to arrive.
        if (LibraryPanel.IsKeyboardFocusWithin)
        {
            Focus();
        }

        _gridPosition.KeepWhile(_viewModel.Layout.ToggleLibraryPanel, isGettingNarrower: !LibraryPanel.IsVisible);
    }

    private void OnToggleLibraryPanel(object sender, RoutedEventArgs e) => ToggleLibraryPanel();

    private void OnLibraryButtonDragEnter(object sender, DragEventArgs e)
    {
        if (DragItems.Read(e.Data) is { Count: > 0 })
        {
            ShowLibraryPanel();
        }
    }

    // It only opens the panel; the songs go onto a playlist in there.
    private void OnLibraryButtonDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    // Panel edges: each drag step goes into the theme (see PanelLayoutViewModel).
    private void OnLibraryPanelDragDelta(object sender, DragDeltaEventArgs e) => _viewModel.Layout.ResizeLibraryPanel(e.HorizontalChange);

    private void OnAlbumPanelDragDelta(object sender, DragDeltaEventArgs e) => _viewModel.Layout.ResizeAlbumPanel(e.HorizontalChange);

    // The selected albums are always the same list, so the menu does not notice that others are in it.
    private void OnAlbumMenuOpening(object sender, ContextMenuEventArgs e) => _viewModel.Pins.RefreshCommands();

    private void OnFoldRightPanel(object sender, RoutedEventArgs e) => FoldRightPanel();

    private void FoldRightPanel() =>
        _panelFold.SlideAway(_viewModel.Layout.FoldRightPanel, (double)FindResource("BarSongWidth"));

    private void OnPanelDragStarted(object sender, DragStartedEventArgs e) => SetFollowingDrag(true);

    private void SetFollowingDrag(bool isFollowing)
    {
        AlbumGrid.IsFollowingDrag = isFollowing;
        ArtistGrid.Tiles.IsFollowingDrag = isFollowing;
        PlaylistAlbumGrid.IsFollowingDrag = isFollowing;
    }

    private void OnRightPanelDragStarted(object sender, DragStartedEventArgs e)
    {
        SetFollowingDrag(true);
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

    // Not below the row's smallest height, or the audio picture would shrink along to leave the cover its size.
    private void OnQueueDragDelta(object sender, DragDeltaEventArgs e) => _viewModel.Layout.ResizeQueue(
        Math.Max(QueueRow.MinHeight, QueueRow.ActualHeight - e.VerticalChange),
        NowPlayingRow.ActualHeight + QueueRow.ActualHeight);

    // The scrollbar takes width from the rows but not from the column names above them.
    private void OnPlaylistScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportWidth > 0)
        {
            PlaylistHeader.Margin = PlaylistHeader.Margin with { Right = Math.Max(0, PlaylistTrackList.ActualWidth - e.ViewportWidth) };
        }
    }

    private void OnPanelDragCompleted(object sender, DragCompletedEventArgs e)
    {
        // The last movement still belongs to the drag, also when it is not laid out yet.
        UpdateLayout();
        SetFollowingDrag(false);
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

    // "Add to playlist" submenu: adds what is selected in the list the menu was opened on.
    private void OnAddToPlaylistClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: PlaylistItemViewModel playlist } item && PickedItems(item) is { Length: > 0 } items)
        {
            _viewModel.Playlists.AddToPlaylistCommand.Execute(new PlaylistAddition(playlist, items));
        }
    }

    private void OnRateClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: Choice<int> stars } item && PickedItems(item) is { Length: > 0 } items)
        {
            _viewModel.Tools.Ratings.RateCommand.Execute(new SongRatingPick(items, stars.Value));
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

        return node is System.Windows.Controls.ContextMenu menu ? MenuSelection.Of(menu) : null;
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

    // Capture lost without a release (e.g. Alt+Tab mid-drag): finish the seek rather than freeze the bar. Its own knob
    // taking the capture over is still the same drag.
    private void OnSeekBarLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (Mouse.Captured is not Visual holder || !SeekBar.IsAncestorOf(holder))
        {
            _viewModel.Player.CommitSeek();
        }
    }
}
