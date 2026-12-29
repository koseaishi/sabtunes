using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Controls;

/// <summary>
/// A small upright peak meter that marks the current song in a list: two bars, left and right, that move with the
/// music, as much in quiet songs as in loud ones. In silence, two dots remain.
/// When playback pauses, the bars draw together into a triangle.
/// </summary>
public sealed class PeakBars : FrameworkElement
{
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive),
        typeof(bool),
        typeof(PeakBars),
        new PropertyMetadata(false, (d, _) => ((PeakBars)d).OnIsActiveChanged()));

    public static readonly DependencyProperty LevelSourceProperty = DependencyProperty.Register(
        nameof(LevelSource),
        typeof(Func<StereoLevel>),
        typeof(PeakBars),
        new PropertyMetadata(null, (d, _) => ((PeakBars)d)._follower.Update()));

    public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
        nameof(FillBrush),
        typeof(Brush),
        typeof(PeakBars),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PausedBrushProperty = DependencyProperty.Register(
        nameof(PausedBrush),
        typeof(Brush),
        typeof(PeakBars),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    // How far the bars have become the triangle, from 0 to 1.
    private static readonly DependencyProperty MorphProperty = DependencyProperty.Register(
        nameof(Morph),
        typeof(double),
        typeof(PeakBars),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double BarWidth = 3;
    private const double BarGap = 1;
    private const double FullWidth = (BarWidth * 2) + BarGap;

    private static readonly Duration MorphDuration = TimeSpan.FromMilliseconds(340);

    // Changed on every frame. Drawn once and then only reshaped, which spares a layout pass.
    private readonly BarShape _left = new();
    private readonly BarShape _right = new();
    private readonly PathGeometry _shape;

    private readonly LevelNormalizer _normalizer = new();
    private readonly LevelFollower _follower;

    // Where the bars were when the music paused. They change into the triangle from there instead of falling meanwhile.
    private StereoLevel _levelAtPause;

    public PeakBars()
    {
        // One shape, so that no seam shows where the halves of the triangle meet.
        _shape = new PathGeometry([_left.Figure, _right.Figure], FillRule.Nonzero, transform: null);
        _follower = new LevelFollower(this, () => IsActive ? LevelSource : null, LayOutBars, _normalizer.Next);
    }

    /// <summary>Gets or sets a value indicating whether music plays; without it, the triangle shows.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>Gets or sets how to read the current level. Asked on every frame while active.</summary>
    public Func<StereoLevel>? LevelSource
    {
        get => (Func<StereoLevel>?)GetValue(LevelSourceProperty);
        set => SetValue(LevelSourceProperty, value);
    }

    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the triangle.</summary>
    public Brush? PausedBrush
    {
        get => (Brush?)GetValue(PausedBrushProperty);
        set => SetValue(PausedBrushProperty, value);
    }

    /// <summary>Gets how far the bars have become the triangle, from 0 to 1.</summary>
    internal double Morph => (double)GetValue(MorphProperty);

    /// <summary>Gets a value indicating whether the meter asks for the level on every frame.</summary>
    internal bool IsMeasuring => _follower.IsMeasuring;

    /// <summary>Gets the level the bars stand at, or stood at when the music paused.</summary>
    internal StereoLevel DrawnLevel => IsActive ? _follower.ShownLevel : _levelAtPause;

    /// <summary>Gets how high the bars are, in pixels.</summary>
    internal (double Left, double Right) BarHeights => (_left.Height, _right.Height);

    /// <summary>Moves the bars on by one frame.</summary>
    /// <param name="measured">The level now.</param>
    /// <param name="elapsed">The time since the last frame.</param>
    internal void Advance(StereoLevel measured, TimeSpan elapsed) => _follower.Advance(measured, elapsed);

    protected override Size MeasureOverride(Size availableSize) => new(FullWidth, 0);

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        LayOutBars();
        if (PauseMorph.Fade(Morph) > 0)
        {
            drawingContext.DrawGeometry(PausedBrush, null, _shape);
        }

        if (Morph < 1)
        {
            drawingContext.PushOpacity(1 - PauseMorph.Fade(Morph));
            drawingContext.DrawGeometry(FillBrush, null, _shape);
            drawingContext.Pop();
        }
    }

    // Shows the change between bars and triangle, or only its end where nobody sees it start.
    private void OnIsActiveChanged()
    {
        if (!IsActive)
        {
            _levelAtPause = _follower.ShownLevel;
        }
        else if (Morph < 1)
        {
            // Resumed before the triangle was finished: the bars are still partly where they were.
            _follower.ContinueFrom(_levelAtPause);
        }

        _follower.Update();

        var target = IsActive ? 0d : 1d;
        if (IsLoaded && IsVisible && Motion.IsWanted(this))
        {
            // From wherever an earlier change has got to.
            var change = new DoubleAnimation(target, MorphDuration)
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            BeginAnimation(MorphProperty, change);
        }
        else
        {
            BeginAnimation(MorphProperty, null);
            SetValue(MorphProperty, target);
        }
    }

    private void LayOutBars()
    {
        _left.Show(PauseMorph.Left(Bar(0, DrawnLevel.Left), Morph));
        _right.Show(PauseMorph.Right(Bar(BarWidth + BarGap, DrawnLevel.Right), Morph));
    }

    // Never lower than wide, so that the song stays marked in a silent part.
    private Rect Bar(double x, double level)
    {
        var height = Math.Min(ActualHeight, Math.Max(BarWidth, ActualHeight * level));
        return new Rect(x, ActualHeight - height, BarWidth, height);
    }

    // Four corners that can be moved without drawing again.
    private sealed class BarShape
    {
        private readonly LineSegment _topRight = new();
        private readonly LineSegment _bottomRight = new();
        private readonly LineSegment _bottomLeft = new();

        public BarShape()
        {
            Figure = new PathFigure(default, [_topRight, _bottomRight, _bottomLeft], closed: true);
        }

        public PathFigure Figure { get; }

        public double Height => _bottomLeft.Point.Y - Figure.StartPoint.Y;

        public void Show(BarPose pose)
        {
            Figure.StartPoint = pose.TopLeft;
            _topRight.Point = pose.TopRight;
            _bottomRight.Point = pose.BottomRight;
            _bottomLeft.Point = pose.BottomLeft;
        }
    }
}
