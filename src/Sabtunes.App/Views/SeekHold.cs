using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Controls;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Lets a seek bar be held: playback position updates do not move it meanwhile, and the seek happens on release.
/// </summary>
internal sealed class SeekHold
{
    private readonly GlidingSlider _seekBar;
    private readonly PlayerViewModel _player;

    public SeekHold(GlidingSlider seekBar, PlayerViewModel player)
    {
        _seekBar = seekBar;
        _player = player;

        // handledEventsToo: with IsMoveToPointEnabled the slider handles clicks on its track itself,
        // so ordinary handlers would never see the press that starts a seek.
        seekBar.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnMouseDown), handledEventsToo: true);
        seekBar.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(OnMouseUp), handledEventsToo: true);
        seekBar.PreviewMouseMove += OnMouseMove;
        seekBar.LostMouseCapture += OnLostMouseCapture;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _player.BeginSeek();

        // Capture so the release reaches us even off the bar. Grabbing the thumb takes the capture over.
        _seekBar.CaptureMouse();
    }

    // Dragging after clicking the track (not the thumb) keeps scrubbing.
    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_seekBar.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed
            || _seekBar.Template.FindName("PART_Track", _seekBar) is not Track track)
        {
            return;
        }

        _seekBar.Value = track.ValueFromPoint(e.GetPosition(track));
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_seekBar.IsMouseCaptured)
        {
            _seekBar.ReleaseMouseCapture();
        }

        _player.CommitSeek();
    }

    // Capture lost without a release (e.g. Alt+Tab mid-drag): finish the seek rather than freeze the bar. Its own knob
    // taking the capture over is still the same drag.
    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (Mouse.Captured is not Visual holder || !_seekBar.IsAncestorOf(holder))
        {
            _player.CommitSeek();
        }
    }
}
