namespace Sabtunes.App.Controls;

/// <summary>
/// The part of a song that a zoomed picture shows, and the playing position in it, in seconds. It moves along with the
/// music as long as the position is in it, and stays put while the user looks at another part.
/// </summary>
/// <remarks>
/// After a seek both glide to their new places: each is drawn a little off, and the difference shrinks with every frame.
/// </remarks>
internal sealed class TimeWindow
{
    private const double Shortest = 2;

    // Of what is shown: closer than this, the rest of a glide is invisible.
    private const double FinishShare = 1 / 4000.0;

    private double _start;
    private double _startLag;
    private double _positionLag;

    /// <summary>Gets the length of the song.</summary>
    public double Length { get; private set; }

    /// <summary>Gets how much is shown.</summary>
    public double Seconds { get; private set; }

    /// <summary>Gets the first moment to draw.</summary>
    public double Start => Math.Clamp(_start + _startLag, 0, LatestStart);

    /// <summary>Gets where to draw the playing position.</summary>
    public double Position => PlayingPosition + _positionLag;

    /// <summary>Gets the playing position itself.</summary>
    public double PlayingPosition { get; private set; }

    /// <summary>Gets a value indicating whether something is still on its way.</summary>
    public bool IsGliding => _startLag != 0 || _positionLag != 0;

    private double LatestStart => Math.Max(0, Length - Seconds);

    /// <summary>Changes the length of the song. What shows all of it goes on doing so, and the position is drawn where it was.</summary>
    /// <param name="length">The length.</param>
    public void Resize(double length)
    {
        var isWhole = Seconds >= Length;
        var shownShare = Length > 0 ? Position / Length : (double?)null;
        Length = Math.Max(0, length);
        Show(Start, isWhole ? Length : Seconds);
        _positionLag = shownShare is { } share ? (share * Length) - PlayingPosition : 0;
    }

    /// <summary>Shows the whole song.</summary>
    public void ShowAll() => Show(0, Length);

    /// <summary>Shows more or less of the song. One moment stays where it is in the picture.</summary>
    /// <param name="moment">The moment that stays.</param>
    /// <param name="factor">How many times more is shown; below 1 for less.</param>
    public void Zoom(double moment, double factor)
    {
        if (Seconds <= 0)
        {
            return;
        }

        var seconds = Math.Clamp(Seconds * factor, Math.Min(Shortest, Length), Length);
        Show(moment - ((moment - Start) * seconds / Seconds), seconds);
    }

    /// <summary>Moves to a later part of the song, or an earlier one.</summary>
    /// <param name="seconds">How far; negative for earlier.</param>
    public void Pan(double seconds) => Show(Start + seconds, Seconds);

    /// <summary>Tells whether a moment is drawn.</summary>
    /// <param name="moment">The moment.</param>
    /// <returns><see langword="true"/> if it is.</returns>
    public bool Contains(double moment) => IsWithin(moment, Start);

    /// <summary>Plays on to a position. Past the middle it stays where it is in the picture, and the song moves by.</summary>
    /// <param name="position">The position.</param>
    public void PlayTo(double position)
    {
        var last = PlayingPosition;
        PlayingPosition = position;
        var held = Math.Max(last, _start + (Seconds / 2));
        if (IsWithin(last, _start) && position > held)
        {
            _start = Math.Min(_start + position - held, LatestStart);
        }
    }

    /// <summary>Glides to a position, and has the window follow if it is out of sight.</summary>
    /// <param name="position">The position.</param>
    public void SeekTo(double position)
    {
        PutAt(position);
        if (!IsWithin(position, _start))
        {
            var start = Math.Clamp(position - (Seconds / 2), 0, LatestStart);
            _startLag += _start - start;
            _start = start;
        }
    }

    /// <summary>Glides to a position but keeps the window where it is, while the user holds on to it.</summary>
    /// <param name="position">The position.</param>
    public void PutAt(double position)
    {
        _positionLag += PlayingPosition - position;
        PlayingPosition = position;
    }

    /// <summary>Moves a glide on by one frame; the path is the same at any frame rate.</summary>
    /// <param name="elapsed">The time since the last frame.</param>
    /// <param name="friction">The time in which the remaining distance shrinks to about a third.</param>
    public void Advance(TimeSpan elapsed, TimeSpan friction)
    {
        var left = Math.Exp(-elapsed / friction);
        _startLag *= left;
        _positionLag *= left;
        if (Math.Max(Math.Abs(_startLag), Math.Abs(_positionLag)) < Seconds * FinishShare)
        {
            Settle();
        }
    }

    /// <summary>Ends a glide at once.</summary>
    public void Settle() => _startLag = _positionLag = 0;

    private bool IsWithin(double moment, double start) => moment >= start && moment <= start + Seconds;

    private void Show(double start, double seconds)
    {
        Seconds = seconds;
        _start = Math.Clamp(start, 0, LatestStart);
        _startLag = 0;
    }
}
