namespace Sabtunes.App.Controls;

/// <summary>
/// Decides where a scroll ends near a list's resting place: coming back to it catches there, and pushing on
/// without a pause gets past it.
/// </summary>
internal sealed class RestMagnet
{
    // A scroll that stops this little short of the resting place is drawn the rest of the way.
    private const double ReachInRows = 1.5;

    // How far past the resting place one scroll must push to break free. More than a notch, which is three rows.
    private const double HoldInRows = 4;

    // Offsets this close are the same place: sums of fractional row heights differ in their last digits.
    private const double SamePlace = 0.5;

    // A longer pause than this ends the scroll; the next one starts from the resting place and moves freely.
    private static readonly TimeSpan MaximumPause = TimeSpan.FromMilliseconds(180);

    private bool _isHolding;
    private double _pushedPast;
    private TimeSpan _lastPushAt;

    /// <summary>Finds where a push of the wheel ends.</summary>
    /// <param name="start">The offset the push adds to.</param>
    /// <param name="movement">How far it asks to go; negative is up.</param>
    /// <param name="rest">The offset of the resting place.</param>
    /// <param name="rowHeight">The height of a row.</param>
    /// <param name="now">When it happened, on any steady clock.</param>
    /// <returns>The offset to scroll to.</returns>
    public double FindTarget(double start, double movement, double rest, double rowHeight, TimeSpan now)
    {
        if (Math.Abs(start - rest) < SamePlace)
        {
            start = rest;
        }

        var isSameScroll = now - _lastPushAt <= MaximumPause;
        _lastPushAt = now;

        if (_isHolding && isSameScroll && start == rest && Math.Sign(movement) == Math.Sign(_pushedPast))
        {
            _pushedPast += movement;
            _isHolding = Math.Abs(_pushedPast) <= HoldInRows * rowHeight;
            return _isHolding ? rest : start + movement;
        }

        _isHolding = false;
        var target = start + movement;
        if (start == rest || Math.Sign(rest - start) != Math.Sign(movement))
        {
            return target;
        }

        var past = (target - rest) * Math.Sign(movement);
        if (past < -ReachInRows * rowHeight || past > HoldInRows * rowHeight)
        {
            return target;
        }

        // Never zero, so the direction is remembered even when the push ends exactly here.
        _isHolding = true;
        _pushedPast = Math.Max(past, double.Epsilon) * Math.Sign(movement);
        return rest;
    }

    /// <summary>Whether an offset is close enough to the resting place to be drawn to it.</summary>
    /// <param name="offset">The offset.</param>
    /// <param name="rest">The offset of the resting place.</param>
    /// <param name="rowHeight">The height of a row.</param>
    /// <returns><see langword="true"/> when letting go of the scroll bar here returns to the resting place.</returns>
    public static bool IsInReach(double offset, double rest, double rowHeight) =>
        Math.Abs(offset - rest) <= ReachInRows * rowHeight;
}
