using System.Windows;

namespace Sabtunes.App.Controls;

/// <summary>
/// How far a tile is drawn from its place, shrinking to nothing like a spring without bounce: it sets off gently,
/// slows down gently, and keeps its speed when its place changes along the way.
/// </summary>
internal sealed class TileShift
{
    /// <summary>The <see cref="SpringRate"/> at which 95 % of the way takes about 0.08 seconds.</summary>
    public const double GlideRate = 56;

    /// <summary>
    /// The <see cref="SpringRate"/> for changing rows while the width is dragged, which happens again and again: 95 %
    /// of the way takes about 0.12 seconds.
    /// </summary>
    public const double RowChangeRate = 40;

    /// <summary>
    /// The <see cref="SpringRate"/> for moving together or apart in the same row while the width is dragged: 95 % of the
    /// way takes about 0.16 seconds. The way is short, and quicker it would look like a jump.
    /// </summary>
    public const double SpacingChangeRate = 30;

    /// <summary>
    /// The <see cref="SpringRate"/> for places that keep moving with the mouse: the tile is one or two frames behind.
    /// </summary>
    public const double FollowRate = 150;

    // Below these, in pixels and pixels per second, the remaining movement is invisible.
    private const double FinishDistance = 0.5;
    private const double FinishSpeed = 10;

    // What is left of a far-travelling tile halfway.
    private const double FaintestOpacity = 0.1;

    // In tile widths: up to the first a tile does not fade at all, from the third on it fades fully.
    private const double NearJourney = 1;
    private const double FarJourney = 3;

    // How long a change of spacing keeps its own rate, and how long the rate then takes to rise to that of following
    // the mouse. Without the rise the tile would leap; without an end it would trail behind for the whole drag.
    private static readonly TimeSpan SpacingChangeTime = TimeSpan.FromMilliseconds(160);
    private static readonly TimeSpan CatchUpTime = TimeSpan.FromMilliseconds(100);

    private Vector _velocity;
    private TimeSpan _delay;
    private double _springRate = GlideRate;

    // Set while the tile moves to its new spacing and catches up with the mouse.
    private TimeSpan? _sinceSpacingChange;

    // How far away the tile was at most since it last rested.
    private double _journey;

    public Vector Offset { get; set; }

    /// <summary>Gets or sets how quick the tile is, per second. Higher is quicker.</summary>
    public double SpringRate
    {
        get => _springRate;
        set
        {
            _springRate = value;
            _sinceSpacingChange = null;
        }
    }

    /// <summary>Gets whether the tile is moving to its new spacing, or catching up with the mouse after that.</summary>
    public bool IsChangingSpacing => _sinceSpacingChange is not null;

    public TileTravel Travel { get; set; }

    /// <summary>Gets whether the tile is moving or waiting for its turn to.</summary>
    public bool HasSetOff { get; private set; }

    public bool IsFinished => Offset.Length == 0 && _velocity.Length == 0;

    /// <summary>Lets the tile move.</summary>
    /// <param name="delay">How long it waits first.</param>
    public void SetOff(TimeSpan delay)
    {
        HasSetOff = true;
        _delay = delay;
    }

    /// <summary>Moves the tile to its new spacing at an easy pace, then closer and closer behind the mouse.</summary>
    public void ChangeSpacing()
    {
        SpringRate = SpacingChangeRate;
        _sinceSpacingChange = TimeSpan.Zero;
    }

    /// <summary>
    /// Works out how solid to draw the tile. One that crosses much of the screen covers so much ground per frame that
    /// the eye sees separate copies of it, so it fades on the way and is solid where it leaves and arrives. At an end
    /// out of view it is invisible instead: solid, it would flash up at the edge of the list.
    /// </summary>
    /// <param name="tileWidth">The width of a tile.</param>
    /// <returns>The opacity, from 0 to 1.</returns>
    public double FindOpacity(double tileWidth)
    {
        if (_journey == 0)
        {
            return 1;
        }

        // From 1 where the tile leaves, through 0 halfway, to -1 where it arrives.
        var progress = (2 * Math.Min(1, Offset.Length / _journey)) - 1;
        var solidity = progress * progress;
        if (Travel != TileTravel.WithinView)
        {
            var isAtVisibleEnd = Travel == TileTravel.OutOfView ? progress > 0 : progress < 0;
            return isAtVisibleEnd ? solidity : 0;
        }

        if (_journey <= NearJourney * tileWidth)
        {
            return 1;
        }

        var strength = Math.Min(1, (_journey - (NearJourney * tileWidth)) / ((FarJourney - NearJourney) * tileWidth));
        return 1 - (strength * (1 - FaintestOpacity) * (1 - solidity));
    }

    /// <summary>Moves on by one frame; at a steady rate the path is the same at any frame rate.</summary>
    /// <param name="elapsed">The time since the last frame.</param>
    public void Advance(TimeSpan elapsed)
    {
        _journey = Math.Max(_journey, Offset.Length);
        if (elapsed <= _delay)
        {
            _delay -= elapsed;
            return;
        }

        // The exact solution of a critically damped spring.
        var seconds = (elapsed - _delay).TotalSeconds;
        _delay = TimeSpan.Zero;
        var decay = Math.Exp(-SpringRate * seconds);
        var pull = _velocity + (Offset * SpringRate);
        Offset = (Offset + (pull * seconds)) * decay;
        _velocity = (_velocity - (pull * (SpringRate * seconds))) * decay;
        CatchUp(elapsed);

        if (Offset.Length < FinishDistance && _velocity.Length < FinishSpeed)
        {
            Offset = default;
            _velocity = default;
            HasSetOff = false;
            _journey = 0;
        }
    }

    private void CatchUp(TimeSpan elapsed)
    {
        if (_sinceSpacingChange is not { } before)
        {
            return;
        }

        var since = before + elapsed;
        var progress = Math.Clamp((since - SpacingChangeTime) / CatchUpTime, 0, 1);
        _springRate = SpacingChangeRate + (progress * (FollowRate - SpacingChangeRate));
        _sinceSpacingChange = progress < 1 ? since : null;
    }
}
