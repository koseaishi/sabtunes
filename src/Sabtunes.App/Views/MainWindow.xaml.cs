using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Sabtunes.App.Services;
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
    private readonly ThemeStudioLauncher _themeStudio;
    private readonly SystemMediaSession _mediaSession;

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
        AlbumArt.SetLoader(this, thumbnailLoader);
        CoverArt.SetLoader(this, coverLoader);
        RestorePlacement(settings.Current.Window);

        // handledEventsToo: with IsMoveToPointEnabled the slider handles clicks on its track itself,
        // so ordinary handlers would never see the press that starts a seek.
        SeekBar.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnSeekBarMouseDown), handledEventsToo: true);
        SeekBar.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnSeekBarMouseUp), handledEventsToo: true);
        SeekBar.PreviewMouseMove += OnSeekBarMouseMove;
        SeekBar.LostMouseCapture += OnSeekBarLostMouseCapture;

        _viewModel.Queue.PropertyChanged += OnQueuePropertyChanged;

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

    private void OnRightPanelDragDelta(object sender, DragDeltaEventArgs e) => _viewModel.Layout.ResizeRightPanel(-e.HorizontalChange);

    private void OnQueueDragDelta(object sender, DragDeltaEventArgs e) =>
        _viewModel.Layout.ResizeQueue(QueueRow.ActualHeight - e.VerticalChange, NowPlayingRow.ActualHeight + QueueRow.ActualHeight);

    private void OnPanelDragCompleted(object sender, DragCompletedEventArgs e) => _viewModel.Layout.FinishResize();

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

    // Keep the playing track visible as playback moves through the queue.
    private void OnQueuePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(QueueViewModel.CurrentRow) && _viewModel.Queue.CurrentRow is { } row)
        {
            QueueList.ScrollIntoView(row);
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
