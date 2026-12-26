namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Where a row of the musical picture finds its strength in one measured spectrum.
/// </summary>
/// <param name="Row">The row.</param>
/// <param name="FirstBin">The first measured frequency that belongs to it.</param>
/// <param name="LastBin">The last one.</param>
/// <param name="Blend">For a row between two measured frequencies, how close it is to the last one; otherwise -1.</param>
/// <param name="Weight">How much of the row comes from this spectrum.</param>
internal readonly record struct RowSource(int Row, int FirstBin, int LastBin, float Blend, float Weight)
{
    private const float Peak = -1;

    // Rows narrower than this many measured frequencies are read between two of them.
    private const double NarrowRow = 1.5;

    // How far, in octaves, two neighbouring spectra are mixed on either side of where they meet.
    private const double MixRange = 0.4;

    // Where a spectrum of the full rate, half the rate and so on hands over to the next, from high to low sounds.
    private static readonly double[] Meetings = [2800, 700, 180];

    /// <summary>Gets the number of spectra the picture is put together from.</summary>
    public static int SpectrumCount => Meetings.Length + 1;

    /// <summary>Finds the rows that one of the spectra has a part in.</summary>
    /// <param name="spectrum">Which one: 0 for the full sample rate, 1 for half of it and so on.</param>
    /// <param name="sampleRate">The full samples per second.</param>
    /// <param name="size">The number of samples each spectrum looks at.</param>
    /// <returns>The rows.</returns>
    public static RowSource[] FindFor(int spectrum, int sampleRate, int size)
    {
        var binsPerHertz = size * Math.Pow(2, spectrum) / sampleRate;
        var halfRow = Math.Pow(2, 0.5 / MusicalScale.RowsPerOctave);
        var sources = new List<RowSource>();
        for (var row = 0; row < MusicalScale.RowCount; row++)
        {
            var frequency = MusicalScale.FrequencyOf(row);
            var weight = WeightOf(spectrum, frequency);
            var (low, high) = (frequency / halfRow * binsPerHertz, frequency * halfRow * binsPerHertz);
            if (weight <= 0 || high + 1 >= size / 2)
            {
                continue;
            }

            var middle = frequency * binsPerHertz;
            sources.Add(high - low < NarrowRow
                ? new RowSource(row, (int)middle, (int)middle + 1, (float)(middle - Math.Floor(middle)), weight)
                : new RowSource(row, (int)Math.Round(low), (int)Math.Round(high), Peak, weight));
        }

        return [.. sources];
    }

    /// <summary>Reads the row's strength.</summary>
    /// <param name="powers">The measured spectrum.</param>
    /// <returns>Its part of the row's power.</returns>
    public float Read(ReadOnlySpan<float> powers)
    {
        if (Blend >= 0)
        {
            return Weight * ((powers[FirstBin] * (1 - Blend)) + (powers[LastBin] * Blend));
        }

        var peak = 0f;
        for (var bin = FirstBin; bin <= LastBin; bin++)
        {
            peak = Math.Max(peak, powers[bin]);
        }

        return Weight * peak;
    }

    private static float WeightOf(int spectrum, double frequency)
    {
        // How many meetings the frequency lies below, with a slope around each.
        var place = Meetings.Sum(meeting => Math.Clamp((Math.Log2(meeting / frequency) / (2 * MixRange)) + 0.5, 0, 1));
        return (float)Math.Max(0, 1 - Math.Abs(place - spectrum));
    }
}
