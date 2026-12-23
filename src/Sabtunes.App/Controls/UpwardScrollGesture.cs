namespace Sabtunes.App.Controls;

/// <summary>
/// Measures how fast an upward scroll is moving right now. A pause ends it; the next step starts a new one.
/// </summary>
internal sealed class UpwardScrollGesture
{
    private static readonly TimeSpan MaximumPause = TimeSpan.FromMilliseconds(180);

    // Only recent steps count, so a scroll that starts fast and then slows down is slow. Longer than
    // MaximumPause, so the step before the latest one is always included.
    private static readonly TimeSpan MeasuredTime = TimeSpan.FromMilliseconds(200);

    private readonly Queue<(double Distance, TimeSpan At)> _recentSteps = new();
    private TimeSpan _lastMovedAt;

    /// <summary>The recent speed; 0 for a single step, which has no duration to measure.</summary>
    public double PixelsPerSecond
    {
        get
        {
            if (!_recentSteps.TryPeek(out var first) || _lastMovedAt <= first.At)
            {
                return 0;
            }

            // The first step only starts the clock: how long it took is unknown.
            return _recentSteps.Skip(1).Sum(step => step.Distance) / (_lastMovedAt - first.At).TotalSeconds;
        }
    }

    /// <summary>Whether the scroll is still going on at the given time.</summary>
    /// <param name="now">The time, on the clock used for <see cref="Add"/>.</param>
    /// <returns><see langword="false"/> before the first step and after a pause.</returns>
    public bool IsMovingAt(TimeSpan now) => _recentSteps.Count > 0 && now - _lastMovedAt <= MaximumPause;

    /// <summary>Adds a scroll step.</summary>
    /// <param name="distance">How far up it moved, in pixels.</param>
    /// <param name="now">When it happened, on any steady clock.</param>
    public void Add(double distance, TimeSpan now)
    {
        if (!IsMovingAt(now))
        {
            Reset();
        }

        while (_recentSteps.TryPeek(out var first) && now - first.At > MeasuredTime)
        {
            _recentSteps.Dequeue();
        }

        _recentSteps.Enqueue((distance, now));
        _lastMovedAt = now;
    }

    public void Reset() => _recentSteps.Clear();
}
