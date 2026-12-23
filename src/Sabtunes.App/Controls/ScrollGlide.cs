namespace Sabtunes.App.Controls;

/// <summary>
/// A scroll position coasting to a target: fast at first, then slowing down as if by friction.
/// </summary>
internal sealed class ScrollGlide
{
    // Closer than this the remaining movement is invisible.
    private const double FinishDistance = 0.5;

    private readonly TimeSpan _friction;

    /// <summary>Creates a glide that starts finished, at 0.</summary>
    /// <param name="friction">
    /// The time in which the remaining distance shrinks to about a third. Longer feels heavier.
    /// </param>
    public ScrollGlide(TimeSpan friction)
    {
        _friction = friction;
    }

    public double Position { get; set; }

    public double Target { get; set; }

    public bool IsFinished => Position == Target;

    /// <summary>Moves on by one frame; the path is the same at any frame rate.</summary>
    /// <param name="elapsed">The time since the last frame.</param>
    public void Advance(TimeSpan elapsed)
    {
        Position = Target + ((Position - Target) * Math.Exp(-elapsed / _friction));
        if (Math.Abs(Position - Target) < FinishDistance)
        {
            Position = Target;
        }
    }
}
