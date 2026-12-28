using System.Windows.Controls;
using System.Windows.Media;

namespace Sabtunes.App.Views;

/// <summary>
/// One visible scroll through a grid to a place in it: quick at first, then slowing down.
/// </summary>
internal sealed class GridTravel
{
    private const double SlowingPower = 3;

    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(600);

    // A little over one frame at 60 Hz. Frames that create new tiles are slow; they delay the scroll rather than
    // making it leap ahead to catch up.
    private static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(20);

    private readonly ScrollViewer _scroller;
    private readonly double _distance;
    private readonly Func<double?> _findDistanceLeft;
    private readonly Action _arrived;

    private TimeSpan _elapsed;
    private TimeSpan? _lastFrameAt;
    private double _left;

    /// <summary>Initializes a new instance of the <see cref="GridTravel"/> class, and sets off.</summary>
    /// <param name="scroller">What scrolls.</param>
    /// <param name="distance">How far to go, in pixels; negative is up.</param>
    /// <param name="findDistanceLeft">Measures how far it still is, or gives <see langword="null"/> while the place is
    /// not laid out.</param>
    /// <param name="arrived">Called at the end, unless stopped before.</param>
    public GridTravel(ScrollViewer scroller, double distance, Func<double?> findDistanceLeft, Action arrived)
    {
        _scroller = scroller;
        _distance = distance;
        _left = distance;
        _findDistanceLeft = findDistanceLeft;
        _arrived = arrived;

        // The rendering event is static: not stopped, this would keep the grid alive.
        CompositionTarget.Rendering += OnRendering;
    }

    /// <summary>Stays where it is now.</summary>
    public void Stop()
    {
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // The first frame only starts the clock.
        var now = ((RenderingEventArgs)e).RenderingTime;
        var step = now - (_lastFrameAt ?? now);
        _lastFrameAt = now;
        _elapsed += step > LongestStep ? LongestStep : step;
        if (_elapsed >= Duration)
        {
            Stop();
            _arrived();
            return;
        }

        // Measured again each time: rows laid out on the way can turn out higher than the list had guessed.
        var left = _distance * Math.Pow(1 - (_elapsed / Duration), SlowingPower);
        _scroller.ScrollToVerticalOffset(_scroller.VerticalOffset + (_findDistanceLeft() ?? _left) - left);
        _left = left;
    }
}
