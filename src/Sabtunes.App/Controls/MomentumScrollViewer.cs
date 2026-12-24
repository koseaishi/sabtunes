using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Sabtunes.App.Controls;

/// <summary>
/// A scroll viewer with a longer glide that favors its top. Quick scrolling up carries further and, close to
/// the top, coasts all the way there; slow scrolling up stops where it is put. A new <see cref="ContentKey"/>
/// glides back to the top.
/// </summary>
public sealed class MomentumScrollViewer : SmoothScrollViewer
{
    // How much further a quick scroll up carries than the same scroll down.
    private const double UpwardBoost = 1.6;

    // A quick scroll up that would stop this close to the top, as a share of the visible height, reaches it.
    private const double TopZoneShare = 0.4;

    // In pixels per second. Two wheel notches in a row count as quick, a slow drag or touchpad swipe does not.
    private const double MinimumQuickSpeed = 200;

    /// <summary>Identifies the <see cref="ContentKey"/> property.</summary>
    public static readonly DependencyProperty ContentKeyProperty = DependencyProperty.Register(
        nameof(ContentKey),
        typeof(object),
        typeof(MomentumScrollViewer),
        new PropertyMetadata(null, (element, _) => ((MomentumScrollViewer)element).GlideTo(0)));

    private static readonly TimeSpan LongFriction = TimeSpan.FromMilliseconds(85);

    private readonly UpwardScrollGesture _gesture = new();

    public MomentumScrollViewer()
        : base(LongFriction)
    {
    }

    /// <summary>Identifies what is shown; a new value returns to the top.</summary>
    public object? ContentKey
    {
        get => GetValue(ContentKeyProperty);
        set => SetValue(ContentKeyProperty, value);
    }

    private static TimeSpan Now => Stopwatch.GetElapsedTime(0);

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Delta < 0)
        {
            _gesture.Reset();
        }

        base.OnMouseWheel(e);
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        _gesture.Reset();
    }

    protected override void OnScrollChanged(ScrollChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnScrollChanged(e);

        // Measures scroll bar drags; resizing and new content also move the offset, but not by the user's hand.
        if (!IsMouseCaptureWithin || IsGliding || e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0)
        {
            return;
        }

        if (e.VerticalChange < 0)
        {
            _gesture.Add(-e.VerticalChange, Now);
        }
        else if (e.VerticalChange > 0)
        {
            _gesture.Reset();
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);

        // Letting go of the scroll bar while it moves up quickly keeps the movement going.
        if (_gesture.IsMovingAt(Now) && IsQuick() && IsInTopZone(VerticalOffset))
        {
            GlideTo(0);
        }

        _gesture.Reset();
    }

    protected override double FindWheelTarget(double start, double movement)
    {
        if (movement >= 0)
        {
            return start + movement;
        }

        _gesture.Add(-movement, Now);
        if (!IsQuick())
        {
            return start + movement;
        }

        var target = start + (movement * UpwardBoost);
        return IsInTopZone(target) ? 0 : target;
    }

    private bool IsQuick() => _gesture.PixelsPerSecond >= MinimumQuickSpeed;

    private bool IsInTopZone(double offset) => offset <= ViewportHeight * TopZoneShare;
}
