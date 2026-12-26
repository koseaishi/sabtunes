using System.Diagnostics;
using System.Windows;

namespace Sabtunes.App.Controls;

/// <summary>
/// Tells how closely a position has to follow: slowly to where was clicked, and right behind a drag.
/// </summary>
internal sealed class SeekPace
{
    // Seeks that follow each other this closely, by more than this share of what is shown, are a drag elsewhere.
    private const double ScrubStep = 0.001;
    private static readonly TimeSpan ScrubPause = TimeSpan.FromMilliseconds(150);

    private double _pressedAt;
    private long _soughtAt;
    private bool _isScrubbing;

    /// <summary>Gets the friction to glide with.</summary>
    public TimeSpan Friction => _isScrubbing ? GlidingSlider.ScrubFriction : GlidingSlider.Friction;

    /// <summary>The pointer was pressed.</summary>
    /// <param name="x">Where.</param>
    public void Press(double x)
    {
        _pressedAt = x;
        _isScrubbing = false;
    }

    /// <summary>The pointer moved while held down. A plain click keeps the slow glide, even with an unsteady hand.</summary>
    /// <param name="x">Where to.</param>
    public void Drag(double x) =>
        _isScrubbing |= Math.Abs(x - _pressedAt) > SystemParameters.MinimumHorizontalDragDistance;

    /// <summary>The position was changed from elsewhere.</summary>
    /// <param name="share">How far, as a share of what is shown.</param>
    public void Seek(double share)
    {
        if (Math.Abs(share) > ScrubStep)
        {
            var now = Stopwatch.GetTimestamp();
            _isScrubbing = Stopwatch.GetElapsedTime(_soughtAt, now) < ScrubPause;
            _soughtAt = now;
        }
    }
}
