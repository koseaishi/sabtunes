using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Sabtunes.App.Views;

/// <summary>
/// Moves the right panel into the player bar and out of it again.
/// </summary>
/// <remarks>
/// The timeline in the bar gives way to the song, and takes its place back, along with the panel. That lays out only
/// the bar; the window is laid out again only while nothing moves: before the panel rises, and after it has slid away. Doing
/// it during the move, or animating the panel's width, would lay out the album grid in between and drop frames.
/// </remarks>
internal sealed class PanelFold
{
    // Short: the album grid only takes over the room once the panel is gone.
    private static readonly Duration AwayDuration = new(TimeSpan.FromMilliseconds(60));
    private static readonly Duration RiseDuration = new(TimeSpan.FromMilliseconds(260));
    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(140));

    private readonly Window _window;
    private readonly FrameworkElement _panel;
    private readonly FrameworkElement _barSong;
    private readonly FrameworkElement _barSongSlot;
    private readonly TranslateTransform _slide = new();

    // How wide the slot was before the panel folded or came back.
    private double _slotWidthBefore;

    // The slide under way, or null. A slide that something else overtook is no longer this one.
    private DoubleAnimation? _slidingAway;

    /// <summary>Starts following the panel.</summary>
    /// <param name="window">The window holding both.</param>
    /// <param name="panel">The right panel. The player bar has to be drawn over it.</param>
    /// <param name="barSong">What the player bar shows while the panel is folded away.</param>
    /// <param name="barSongSlot">The room for it in the bar, without any width while the panel shows.</param>
    public PanelFold(Window window, FrameworkElement panel, FrameworkElement barSong, FrameworkElement barSongSlot)
    {
        _window = window;
        _panel = panel;
        _barSong = barSong;
        _barSongSlot = barSongSlot;
        _panel.RenderTransform = _slide;
        _panel.IsVisibleChanged += OnPanelVisibleChanged;
    }

    /// <summary>Slides the panel into the bar.</summary>
    /// <param name="fold">Really folds the panel; called once it is out of sight.</param>
    /// <param name="songWidth">How wide the slot for the song will be then.</param>
    public void SlideAway(Action fold, double songWidth)
    {
        if (_slidingAway is not null)
        {
            return;
        }

        if (!_panel.IsVisible || !SystemParameters.ClientAreaAnimation)
        {
            fold();
            return;
        }

        // From where it is now, which is not its place while it is still rising.
        var slide = new DoubleAnimation(_slide.Y, _panel.ActualHeight, AwayDuration) { EasingFunction = AwayEase() };

        // Completed is raised while a frame is being drawn. Folding right there would show the bar's song in that
        // frame, before its fade starts. The panel stays out of sight until then.
        slide.Completed += (_, _) => _window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => Finish(slide, fold));
        _slidingAway = slide;
        _slide.BeginAnimation(TranslateTransform.YProperty, slide);

        _barSongSlot.BeginAnimation(
            FrameworkElement.WidthProperty,
            new DoubleAnimation(_barSongSlot.ActualWidth, songWidth, AwayDuration) { EasingFunction = AwayEase() });
    }

    private void Finish(DoubleAnimation slide, Action fold)
    {
        // Hidden or shown again by something else during the slide: that decided already.
        if (_slidingAway == slide)
        {
            _slidingAway = null;
            fold();
            _slide.BeginAnimation(TranslateTransform.YProperty, null);
        }
    }

    // Gentle enough that the panel visibly moves from the first frame.
    private static SineEase AwayEase() => new() { EasingMode = EasingMode.EaseIn };

    private static CubicEase RiseEase() => new() { EasingMode = EasingMode.EaseOut };

    // However it was folded or brought back: the arrow, a drag, the Theme Studio or another theme.
    private void OnPanelVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _slidingAway = null;
        _slotWidthBefore = _barSongSlot.ActualWidth;

        // Also raised when the whole window appears or goes.
        if (_window.IsLoaded && _window.IsVisible && SystemParameters.ClientAreaAnimation)
        {
            // Normal priority runs before the next frame is drawn, and after the other half has appeared.
            _window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, ShowNewState);
        }
        else
        {
            // Nothing will move, so nothing may keep holding the panel's place or the slot's width either.
            _slide.BeginAnimation(TranslateTransform.YProperty, null);
            _barSongSlot.BeginAnimation(FrameworkElement.WidthProperty, null);
        }
    }

    private void ShowNewState()
    {
        _barSongSlot.BeginAnimation(FrameworkElement.WidthProperty, null);
        _window.UpdateLayout();

        // Already as wide as it gets when the panel slid away.
        if (_barSongSlot.ActualWidth != _slotWidthBefore)
        {
            _barSongSlot.BeginAnimation(
                FrameworkElement.WidthProperty,
                new DoubleAnimation(_slotWidthBefore, _barSongSlot.ActualWidth, RiseDuration, FillBehavior.Stop) { EasingFunction = RiseEase() });
        }

        if (_panel.IsVisible)
        {
            var rise = new DoubleAnimation(_panel.ActualHeight, 0, RiseDuration, FillBehavior.Stop) { EasingFunction = RiseEase() };
            _slide.BeginAnimation(TranslateTransform.YProperty, rise);
        }
        else
        {
            _barSong.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, FadeDuration, FillBehavior.Stop));
        }
    }
}
