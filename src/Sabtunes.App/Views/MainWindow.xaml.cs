using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// The main window. Code-behind only wires view concerns; behavior lives in the view models.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel, ThumbnailImageLoader thumbnailLoader, CoverImageLoader coverLoader)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        AlbumArt.SetLoader(this, thumbnailLoader);
        CoverArt.SetLoader(this, coverLoader);

        // handledEventsToo: with IsMoveToPointEnabled the slider handles clicks on its track itself,
        // so ordinary handlers would never see the press that starts a seek.
        SeekBar.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnSeekBarMouseDown), handledEventsToo: true);
        SeekBar.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnSeekBarMouseUp), handledEventsToo: true);
        SeekBar.PreviewMouseMove += OnSeekBarMouseMove;
        SeekBar.LostMouseCapture += OnSeekBarLostMouseCapture;

        _viewModel.Queue.PropertyChanged += OnQueuePropertyChanged;

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => _viewModel.InitializeCommand.Execute(null);

    private void OnClosing(object? sender, CancelEventArgs e) => _viewModel.CancelBackgroundWork();

    // Preview, because lists use Space to select and would swallow it. Text boxes still get their spaces.
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        _viewModel.Player.PlayPauseCommand.Execute(null);
        e.Handled = true;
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
