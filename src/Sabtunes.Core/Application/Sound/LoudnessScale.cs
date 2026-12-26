namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Turns loudness into heights that suit one song: its own quiet, usual and loud parts get a fixed height each.
/// Drawn as they are, songs mastered to be loud all the way through would be a solid block.
/// </summary>
public sealed class LoudnessScale
{
    private const double QuietHeight = 0.2;
    private const double UsualHeight = 0.55;

    private const double QuietShare = 0.12;
    private const double UsualShare = 0.5;
    private const double LoudShare = 0.99;

    // Smaller differences than these stay small, or a steady tone would jump up and down.
    private const double SmallestLoudRange = 2;
    private const double SmallestQuietRange = 3;

    // In a song that is quiet for half of its time, the quiet half is not what loud parts are measured against.
    private const double LargestLoudRange = 12;

    // Below the quiet parts, heights reach nothing over this many decibels.
    private const double FadeRange = 30;

    private const double SilenceDecibels = -80;

    private readonly double _quiet;
    private readonly double _usual;
    private readonly double _loud;

    private LoudnessScale(double quiet, double usual, double loud)
    {
        _quiet = quiet;
        _usual = usual;
        _loud = loud;
    }

    /// <summary>Creates the scale for a song.</summary>
    /// <param name="levels">Its levels, in any order.</param>
    /// <returns>The scale.</returns>
    public static LoudnessScale FitTo(IReadOnlyCollection<float> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentOutOfRangeException.ThrowIfZero(levels.Count);

        var sorted = levels.ToArray();
        Array.Sort(sorted);
        double DecibelsAt(double share) => Decibels.FromLevel(sorted[(int)(share * (sorted.Length - 1))]);

        var loud = DecibelsAt(LoudShare);
        var usual = Math.Clamp(DecibelsAt(UsualShare), loud - LargestLoudRange, loud - SmallestLoudRange);
        var quiet = Math.Min(DecibelsAt(QuietShare), usual - SmallestQuietRange);
        return new LoudnessScale(quiet, usual, loud);
    }

    /// <summary>Gets how high a level is drawn.</summary>
    /// <param name="level">The level, from 0 to 1.</param>
    /// <returns>The height, from 0 to 1.</returns>
    public double GetHeight(double level)
    {
        var decibels = Decibels.FromLevel(level);
        if (decibels <= SilenceDecibels)
        {
            return 0;
        }

        if (decibels >= _usual)
        {
            return Math.Min(1, UsualHeight + ((1 - UsualHeight) * (decibels - _usual) / (_loud - _usual)));
        }

        return decibels >= _quiet
            ? QuietHeight + ((UsualHeight - QuietHeight) * (decibels - _quiet) / (_usual - _quiet))
            : Math.Max(0, QuietHeight * (1 - ((_quiet - decibels) / FadeRange)));
    }
}
