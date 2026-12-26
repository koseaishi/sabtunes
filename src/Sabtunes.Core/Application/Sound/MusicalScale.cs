namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// The rows of the musical picture: every octave is equally high, as on a piano.
/// </summary>
public static class MusicalScale
{
    /// <summary>The number of rows, enough to reach about 18.6 kHz.</summary>
    public const int RowCount = 236;

    /// <summary>The number of rows for each octave: two for each note, and one to spare.</summary>
    public const int RowsPerOctave = 25;

    // The lowest A of a piano.
    private const double LowestFrequency = 27.5;

    /// <summary>Gets the frequency in the middle of a row.</summary>
    /// <param name="row">The row, counted from the bottom; fractions lie between rows.</param>
    /// <returns>The frequency in hertz.</returns>
    public static double FrequencyOf(double row) => LowestFrequency * Math.Pow(2, row / RowsPerOctave);

    /// <summary>Gets the frequency at a height.</summary>
    /// <param name="share">The height, from 0 at the bottom to 1 at the top.</param>
    /// <returns>The frequency in hertz.</returns>
    public static double FrequencyAt(double share) => FrequencyOf((share * RowCount) - 0.5);

    /// <summary>Gets the height of a frequency.</summary>
    /// <param name="frequency">The frequency in hertz.</param>
    /// <returns>The height, from 0 at the bottom to 1 at the top; beyond that for frequencies outside the picture.</returns>
    public static double ShareOf(double frequency) =>
        ((Math.Log2(frequency / LowestFrequency) * RowsPerOctave) + 0.5) / RowCount;
}
