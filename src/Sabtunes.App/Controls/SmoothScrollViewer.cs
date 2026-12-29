using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// A scroll viewer whose wheel scrolling eases out instead of jumping. It travels as far as a plain
/// <see cref="ScrollViewer"/> would. The content must scroll by pixels, not by items.
/// </summary>
public class SmoothScrollViewer : ScrollViewer
{
    /// <summary>
    /// Identifies the WheelUnit attached property. Inherited, so a list's style can set it for the scroll
    /// viewer in its template.
    /// </summary>
    public static readonly DependencyProperty WheelUnitProperty = DependencyProperty.RegisterAttached(
        "WheelUnit",
        typeof(ScrollWheelUnit),
        typeof(SmoothScrollViewer),
        new FrameworkPropertyMetadata(ScrollWheelUnit.FixedDistance, FrameworkPropertyMetadataOptions.Inherits));

    // What a plain ScrollViewer moves per notch, whatever the Windows wheel setting.
    private const double FixedNotch = 48;

    // Just long enough to see the scroll slow down.
    private static readonly TimeSpan ShortFriction = TimeSpan.FromMilliseconds(45);

    private readonly ScrollGlide _glide;
    private TimeSpan? _lastFrameAt;

    public SmoothScrollViewer()
        : this(ShortFriction)
    {
    }

    /// <summary>Creates a scroll viewer with its own glide length.</summary>
    /// <param name="friction">See <see cref="ScrollGlide"/>.</param>
    protected SmoothScrollViewer(TimeSpan friction)
    {
        _glide = new ScrollGlide(friction);

        // The rendering event is static: staying subscribed would keep this control alive.
        Unloaded += (_, _) => StopGliding();
    }

    protected bool IsGliding { get; private set; }

    public static ScrollWheelUnit GetWheelUnit(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (ScrollWheelUnit)element.GetValue(WheelUnitProperty);
    }

    public static void SetWheelUnit(DependencyObject element, ScrollWheelUnit value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(WheelUnitProperty, value);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (ScrollableHeight <= 0 || e.Delta == 0)
        {
            base.OnMouseWheel(e);
            return;
        }

        // Replaces the base behavior, which jumps a fixed step however small the wheel movement was.
        e.Handled = true;
        var movement = -WheelDistance(e.Delta);
        GlideTo(FindWheelTarget(GlideStart(isUpward: movement < 0), movement));
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        StopGliding();
    }

    /// <summary>Decides where a wheel scroll comes to rest.</summary>
    /// <param name="start">The offset the scroll adds to.</param>
    /// <param name="movement">How far the wheel asked to go, in pixels; negative is up.</param>
    /// <returns>The offset to glide to.</returns>
    protected virtual double FindWheelTarget(double start, double movement) => start + movement;

    /// <summary>Gets the height of the rows of the list being scrolled.</summary>
    /// <param name="rowCount">How many rows it has; at least one.</param>
    /// <returns>The height in pixels.</returns>
    protected virtual double MeasureRowHeight(int rowCount) => ExtentHeight / rowCount;

    protected void GlideTo(double target)
    {
        if (!IsGliding)
        {
            _glide.Position = VerticalOffset;
        }

        _glide.Target = Math.Clamp(target, 0, ScrollableHeight);
        if (Motion.IsReduced(this))
        {
            StopGliding();
            ScrollToVerticalOffset(_glide.Target);
            return;
        }

        if (IsGliding || _glide.IsFinished)
        {
            return;
        }

        IsGliding = true;
        _lastFrameAt = null;
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopGliding()
    {
        if (IsGliding)
        {
            IsGliding = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    // Pushes in the direction of travel add up; a push against it turns around on the spot.
    private double GlideStart(bool isUpward)
    {
        if (!IsGliding)
        {
            return VerticalOffset;
        }

        return _glide.Target < _glide.Position == isUpward ? _glide.Target : _glide.Position;
    }

    private double WheelDistance(int delta) => (double)delta / Mouse.MouseWheelDeltaForOneLine * NotchDistance();

    private double NotchDistance()
    {
        if (GetWheelUnit(this) != ScrollWheelUnit.Row || TemplatedParent is not ItemsControl { Items.Count: > 0 } list)
        {
            return FixedNotch;
        }

        // Windows reports a negative line count when the wheel is set to scroll a page at a time.
        var rows = SystemParameters.WheelScrollLines;
        return rows < 0 ? ViewportHeight : rows * MeasureRowHeight(list.Items.Count);
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // The user took hold of the scroll bar: it decides from here.
        if (IsMouseCaptureWithin)
        {
            StopGliding();
            return;
        }

        // Something else scrolled since the push or the last frame (a key, or a row brought into view): what is
        // left of the glide continues from there rather than undoing it.
        var moved = VerticalOffset - _glide.Position;
        _glide.Position += moved;
        _glide.Target += moved;

        // The first frame only starts the clock.
        var now = ((RenderingEventArgs)e).RenderingTime;
        var elapsed = now - (_lastFrameAt ?? now);
        _lastFrameAt = now;

        // The content may have become shorter since the push.
        _glide.Target = Math.Clamp(_glide.Target, 0, ScrollableHeight);
        _glide.Advance(elapsed);
        ScrollToVerticalOffset(_glide.Position);
        if (_glide.IsFinished)
        {
            StopGliding();
        }
    }
}
