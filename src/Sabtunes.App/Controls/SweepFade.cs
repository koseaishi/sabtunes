using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// Lets a drawing appear from left to right, with a soft edge.
/// </summary>
/// <remarks>
/// Only the edge moves, so nothing is drawn again on the way. Once it is through, the drawing is made again without the
/// mask, which would cost time on every frame.
/// </remarks>
internal sealed class SweepFade
{
    // Of the width of the drawing.
    private const double EdgeWidth = 0.35;

    private static readonly Duration SweepDuration = new(TimeSpan.FromMilliseconds(700));

    private readonly FrameworkElement _element;
    private readonly TranslateTransform _edge = new();
    private readonly LinearGradientBrush _mask;

    // The sweep under way, or null. One that another overtook is no longer this one.
    private DoubleAnimation? _sweep;

    /// <summary>Prepares for an element. Nothing is hidden until <see cref="Start"/>.</summary>
    /// <param name="element">The element, which draws through <see cref="Draw"/>.</param>
    public SweepFade(FrameworkElement element)
    {
        _element = element;
        _mask = new LinearGradientBrush(Colors.Black, Colors.Transparent, new Point(0, 0), new Point(EdgeWidth, 0))
        {
            RelativeTransform = _edge,
        };
    }

    /// <summary>Gets a value indicating whether the drawing is still appearing.</summary>
    public bool IsRunning => _sweep is not null;

    /// <summary>Hides the drawing and lets it appear. Does nothing while nobody can see it.</summary>
    public void Start()
    {
        if (!_element.IsVisible || !Motion.IsWanted(_element))
        {
            return;
        }

        var sweep = new DoubleAnimation(-EdgeWidth, 1, SweepDuration)
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        sweep.Completed += (_, _) =>
        {
            if (_sweep == sweep)
            {
                _sweep = null;
                _element.InvalidateVisual();
            }
        };
        _sweep = sweep;

        // The animation only begins with the next frame; until then all of it would show.
        _edge.BeginAnimation(TranslateTransform.XProperty, null);
        _edge.X = -EdgeWidth;
        _edge.BeginAnimation(TranslateTransform.XProperty, sweep);
        _element.InvalidateVisual();
    }

    /// <summary>Shows all of the drawing at once.</summary>
    public void Stop()
    {
        if (IsRunning)
        {
            _sweep = null;
            _element.InvalidateVisual();
        }
    }

    /// <summary>Draws what is to appear.</summary>
    /// <param name="drawingContext">Where to.</param>
    /// <param name="draw">Draws it, over the full width.</param>
    public void Draw(DrawingContext drawingContext, Action draw)
    {
        if (!IsRunning)
        {
            draw();
            return;
        }

        drawingContext.PushOpacityMask(_mask);
        draw();
        drawingContext.Pop();
    }
}
