using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Views;

namespace Sabtunes.App.Controls;

/// <summary>
/// A slider whose knob glides to a new value instead of jumping there. <see cref="RangeBase.Value"/> changes at once;
/// the template shows <see cref="ShownValue"/>, which follows it. While the knob is dragged it stays under the pointer,
/// and while the track is, right behind it.
/// </summary>
public sealed class GlidingSlider : Slider
{
    public static readonly DependencyProperty ShownValueProperty = DependencyProperty.Register(
        nameof(ShownValue), typeof(double), typeof(GlidingSlider), new PropertyMetadata(0d));

    public static readonly DependencyProperty IsHeldProperty = DependencyProperty.Register(
        nameof(IsHeld), typeof(bool), typeof(GlidingSlider), new PropertyMetadata(false, (d, _) => ((GlidingSlider)d).OnPressed()));

    /// <summary>The friction of a glide after a click or a hotkey: it settles in about a quarter of a second.</summary>
    internal static readonly TimeSpan Friction = TimeSpan.FromMilliseconds(70);

    /// <summary>
    /// The friction while dragging: about one frame behind the pointer, just enough to round off the steps of the mouse.
    /// </summary>
    internal static readonly TimeSpan ScrubFriction = TimeSpan.FromMilliseconds(12);

    // In pixels, so a glide ends once the rest of it is invisible, however long the track is.
    private readonly ScrollGlide _glide = new(Friction);
    private readonly ScrollGlide _scrub = new(ScrubFriction);

    // Where the knob is, as a share of the way: it keeps its place when another track brings another length.
    private double _shownShare;

    private bool _isDraggingKnob;

    // Pressed on the track, or in another control, and moved since. A plain click keeps the slow glide, even with an unsteady hand.
    private bool _isScrubbing;
    private double _pressedShare;
    private TimeSpan? _lastFrameAt;

    public GlidingSlider()
    {
        Unloaded += (_, _) => StopGliding();
    }

    /// <summary>Gets or sets the value the knob is drawn at.</summary>
    public double ShownValue
    {
        get => (double)GetValue(ShownValueProperty);
        set => SetValue(ShownValueProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the user holds the value in another control. The knob then follows as
    /// closely as when it is dragged here.
    /// </summary>
    public bool IsHeld
    {
        get => (bool)GetValue(IsHeldProperty);
        set => SetValue(IsHeldProperty, value);
    }

    /// <summary>Gets a value indicating whether the knob is on its way to the value.</summary>
    internal bool IsGliding { get; private set; }

    private double ValueShare => Maximum > Minimum ? (Value - Minimum) / (Maximum - Minimum) : 0;

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        _isScrubbing |= (IsMouseCaptured || IsHeld)
            && Math.Abs(ValueShare - _pressedShare) * ActualWidth > SystemParameters.MinimumHorizontalDragDistance;
        Follow();
    }

    protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
    {
        base.OnMaximumChanged(oldMaximum, newMaximum);
        Follow();
    }

    protected override void OnGotMouseCapture(MouseEventArgs e)
    {
        base.OnGotMouseCapture(e);
        OnPressed();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _isScrubbing = false;
    }

    protected override void OnThumbDragStarted(DragStartedEventArgs e)
    {
        base.OnThumbDragStarted(e);

        // Caught on its way: go on from where it was grabbed, not from where it was heading.
        _isDraggingKnob = true;
        SetCurrentValue(ValueProperty, ShownValue);
        Follow();
    }

    protected override void OnThumbDragCompleted(DragCompletedEventArgs e)
    {
        base.OnThumbDragCompleted(e);
        _isDraggingKnob = false;
    }

    private void OnPressed()
    {
        _pressedShare = ValueShare;
        _isScrubbing = false;
    }

    private void Follow()
    {
        if (_isDraggingKnob || !IsLoaded || !IsVisible || !Motion.IsWanted(this))
        {
            StopGliding();
            Show(ValueShare);
            return;
        }

        Show(_shownShare);
        if (!IsGliding && _shownShare != ValueShare)
        {
            IsGliding = true;
            _lastFrameAt = null;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void Show(double share)
    {
        _shownShare = share;
        ShownValue = Minimum + (share * (Maximum - Minimum));
    }

    private void StopGliding()
    {
        if (IsGliding)
        {
            IsGliding = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // The first frame only starts the clock.
        var now = ((RenderingEventArgs)e).RenderingTime;
        var elapsed = now - (_lastFrameAt ?? now);
        _lastFrameAt = now;

        var glide = _isScrubbing ? _scrub : _glide;
        glide.Position = _shownShare * ActualWidth;
        glide.Target = ValueShare * ActualWidth;
        glide.Advance(elapsed);
        if (glide.IsFinished)
        {
            StopGliding();
            Show(ValueShare);
        }
        else
        {
            Show(glide.Position / ActualWidth);
        }
    }
}
