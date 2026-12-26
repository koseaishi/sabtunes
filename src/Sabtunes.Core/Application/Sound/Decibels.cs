namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Converts between sample values and decibels.
/// </summary>
internal static class Decibels
{
    // Far below anything audible; keeps the logarithm finite.
    private const double SmallestLevel = 1e-6;

    private const double PerLevelDecade = 20;

    /// <summary>Gets the decibels of a level, where 1 is full scale and 0 dB.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The decibels.</returns>
    public static double FromLevel(double level) => PerLevelDecade * Math.Log10(Math.Max(level, SmallestLevel));
}
