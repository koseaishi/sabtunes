using System.Diagnostics;

namespace Sabtunes.App.Controls;

/// <summary>
/// Keeps the position in a <see cref="TimeWindow"/> up to date. Playing on moves it as it is; to anywhere else it glides
/// like the knob of the seek bar.
/// </summary>
/// <param name="shown">The window.</param>
/// <param name="pace">Told about seeks from elsewhere.</param>
internal sealed class PositionFollower(TimeWindow shown, SeekPace pace)
{
    // In seconds, as everything here. The position moves on in small steps of its own; anything further from the time that
    // has passed is a seek.
    private const double PlayingTolerance = 0.1;

    // A smaller step can come from the position being read in another way when the music pauses or goes on.
    private const double SmallestSeek = 0.5;

    private long _lookedAt = Stopwatch.GetTimestamp();

    /// <summary>The user holds the position.</summary>
    /// <param name="position">Where.</param>
    public void Hold(double position)
    {
        TakeElapsedSeconds();
        shown.PutAt(position);
    }

    /// <summary>Music plays.</summary>
    /// <param name="position">Where it is.</param>
    public void Play(double position)
    {
        if (Math.Abs(position - shown.PlayingPosition - TakeElapsedSeconds()) < PlayingTolerance)
        {
            shown.PlayTo(position);
        }
        else
        {
            GoTo(position);
        }
    }

    /// <summary>Music is paused.</summary>
    /// <param name="position">Where it is.</param>
    public void Rest(double position)
    {
        TakeElapsedSeconds();
        GoTo(position);
    }

    private void GoTo(double position)
    {
        var step = position - shown.PlayingPosition;
        if (shown.Seconds > 0)
        {
            pace.Seek(step / shown.Seconds);
        }

        // The user may be looking at another part, and only a seek takes them away from there.
        if (Math.Abs(step) >= SmallestSeek)
        {
            shown.SeekTo(position);
        }
        else
        {
            shown.PutAt(position);
        }
    }

    private double TakeElapsedSeconds()
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lookedAt, now);
        _lookedAt = now;
        return elapsed.TotalSeconds;
    }
}
