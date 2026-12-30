using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Views;

/// <summary>
/// Slides the audio picture out of the player bar and back into it, and has only the queue make room for it.
/// </summary>
/// <remarks>
/// While it moves, the picture floats over everything else, which is laid out as if it was closed. The window is laid out
/// again only once the picture covers the difference: before it slides away, and after it has come. Animating its height
/// instead would lay out the album grid on every frame.
/// </remarks>
internal sealed class SoundPictureSlide
{
    // Its heading and nothing more.
    private const double SmallestQueue = 44;

    private static readonly double SmallestPicture = ThemeCatalog.Get(ThemeKeys.SoundPictureHeight).Minimum;

    private static readonly Duration OpenDuration = new(TimeSpan.FromMilliseconds(260));
    private static readonly Duration CloseDuration = new(TimeSpan.FromMilliseconds(180));

    private readonly Window _window;
    private readonly SoundPicturePanel _panel;
    private readonly SoundViewModel _sound;
    private readonly QueueSide _side;
    private readonly Thickness _queueMargin;
    private readonly double _queueMinHeight;
    private readonly TranslateTransform _slide = new();

    private bool _isOpen;

    // The slide under way, or null. A slide that something else overtook is no longer this one.
    private DoubleAnimation? _moving;

    /// <summary>Starts following whether the picture is to be shown.</summary>
    /// <param name="window">The window holding everything.</param>
    /// <param name="panel">The picture. The player bar has to be drawn over it, and it over the rest.</param>
    /// <param name="sound">Tells whether it is to be shown.</param>
    /// <param name="side">The panel with the queue.</param>
    public SoundPictureSlide(Window window, SoundPicturePanel panel, SoundViewModel sound, QueueSide side)
    {
        _window = window;
        _panel = panel;
        _sound = sound;
        _side = side;
        _queueMargin = side.Queue.Margin;
        _queueMinHeight = side.QueueRow.MinHeight;
        _panel.RenderTransform = _slide;
        _isOpen = sound.IsPictureShown;
        Settle();

        _sound.PropertyChanged += OnSoundPropertyChanged;
        _panel.SizeChanged += (_, _) => FitRoom();
        _side.Panel.SizeChanged += (_, _) => LimitHeight();
        _side.Panel.IsVisibleChanged += (_, _) => LimitHeight();
        _side.Queue.SizeChanged += (_, _) => LimitHeight();
    }

    /// <summary>Gets a value indicating whether the picture is on its way.</summary>
    public bool IsMoving => _moving is not null;

    private double PictureHeight => Math.Min(_panel.Height, _panel.MaxHeight);

    private void OnSoundPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Raised for every change of the theme.
        if (e.PropertyName != nameof(SoundViewModel.IsPictureShown) || _sound.IsPictureShown == _isOpen)
        {
            return;
        }

        _isOpen = _sound.IsPictureShown;
        if (_window.IsLoaded && _window.IsVisible && Motion.IsWanted(_window))
        {
            Slide();
        }
        else
        {
            _moving = null;
            Settle();
        }
    }

    private void Slide()
    {
        // From where it is now, which is somewhere on the way if it was still moving.
        var from = _panel.Visibility == Visibility.Visible ? _slide.Y : PictureHeight;
        var to = _isOpen ? 0 : PictureHeight;
        var duration = _isOpen ? OpenDuration : CloseDuration;
        IEasingFunction ease = _isOpen ? new CubicEase { EasingMode = EasingMode.EaseOut } : new SineEase { EasingMode = EasingMode.EaseIn };
        var slide = new DoubleAnimation(from, to, duration) { EasingFunction = ease };
        slide.Completed += (_, _) =>
        {
            if (_moving == slide)
            {
                _moving = null;
                Settle();
            }
        };

        // Before the layout, during which the panel gets its size: room is only made at the end.
        _moving = slide;
        _panel.Visibility = Visibility.Visible;
        _panel.Margin = new Thickness(0, -PictureHeight, 0, 0);
        MakeRoom(0);
        _side.Page.BeginAnimation(FrameworkElement.MarginProperty, null);
        _side.Page.Margin = Above(from);
        _window.UpdateLayout();
        _slide.BeginAnimation(TranslateTransform.YProperty, slide);
        _side.Page.BeginAnimation(FrameworkElement.MarginProperty, new ThicknessAnimation(Above(from), Above(to), duration) { EasingFunction = ease });
    }

    // Leaves free what the picture covers when it is moved down by this much.
    private Thickness Above(double slide) => new(0, 0, 0, Math.Max(0, PictureHeight - slide));

    private void Settle()
    {
        _panel.Visibility = _isOpen ? Visibility.Visible : Visibility.Collapsed;
        _panel.Margin = default;
        _slide.BeginAnimation(TranslateTransform.YProperty, null);
        _side.Page.BeginAnimation(FrameworkElement.MarginProperty, null);
        _side.Page.Margin = default;
        MakeRoom(_isOpen ? PictureHeight : 0);
    }

    private void FitRoom()
    {
        if (IsMoving)
        {
            _panel.Margin = new Thickness(0, -PictureHeight, 0, 0);
        }
        else if (_isOpen)
        {
            MakeRoom(PictureHeight);
        }
    }

    // No higher than the queue can make room for, or the cover would have to shrink.
    private void LimitHeight()
    {
        if (!_side.Panel.IsVisible || _side.Panel.Parent is not FrameworkElement content)
        {
            _panel.MaxHeight = double.PositiveInfinity;
            return;
        }

        // The heights of the rows depend on the picture, and limiting it by them would go round in circles. So this
        // starts from what never changes with it: the room of both together, as it was last laid out.
        var (nowPlaying, queue) = (_side.NowPlayingRow, _side.QueueRow);
        var edge = _side.Panel.ActualHeight - nowPlaying.ActualHeight - queue.ActualHeight;
        var height = content.ActualHeight + LayoutInformation.GetLayoutSlot(_panel).Height - edge;
        var share = nowPlaying.Height.Value / (nowPlaying.Height.Value + queue.Height.Value);
        var above = Math.Max(nowPlaying.MinHeight, Math.Min(height * share, nowPlaying.MaxHeight));
        _panel.MaxHeight = Math.Max(SmallestPicture, Math.Floor(height - above - SmallestQueue));
    }

    // The side panel reaches down behind the picture, so its rows keep their heights, and with them the cover. Only what
    // is in the row of the queue ends above the picture.
    private void MakeRoom(double height)
    {
        _side.Panel.Margin = new Thickness(0, 0, 0, -height);
        _side.Queue.Margin = _queueMargin with { Bottom = _queueMargin.Bottom + height };
        _side.QueueRow.MinHeight = Math.Max(_queueMinHeight, height + SmallestQueue);
    }

    /// <summary>The panel with now playing above the queue.</summary>
    /// <param name="Panel">All of it.</param>
    /// <param name="NowPlayingRow">The row of now playing.</param>
    /// <param name="QueueRow">The row of the queue.</param>
    /// <param name="Queue">What is in that row.</param>
    /// <param name="Page">
    /// The page with the playing song, which covers the panel. It makes room along with the picture: there is little on it to lay
    /// out.
    /// </param>
    public sealed record QueueSide(
        FrameworkElement Panel, RowDefinition NowPlayingRow, RowDefinition QueueRow, FrameworkElement Queue, FrameworkElement Page);
}
