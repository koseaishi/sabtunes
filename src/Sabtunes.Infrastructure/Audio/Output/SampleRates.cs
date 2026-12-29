namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Picks the sample rate for a device that cannot play every rate.
/// </summary>
internal static class SampleRates
{
    /// <summary>The highest whole multiple that is tried.</summary>
    private const int LargestMultiple = 8;

    /// <summary>The rates audio devices run at, lowest first.</summary>
    private static readonly int[] Usual = [44100, 48000, 88200, 96000, 176400, 192000, 352800, 384000, 705600, 768000];

    /// <summary>
    /// Picks the track's own rate if possible, so nothing is converted. Otherwise a whole multiple, which converts
    /// best, then the next higher rate, so nothing audible is lost, and only then a lower one.
    /// </summary>
    /// <param name="wanted">The track's rate.</param>
    /// <param name="isSupported">Asks the device.</param>
    /// <returns>The rate, or <see langword="null"/> when the device takes none.</returns>
    public static int? Choose(int wanted, Func<int, bool> isSupported)
    {
        var candidates = new List<int> { wanted };
        for (var multiple = 2; multiple <= LargestMultiple; multiple *= 2)
        {
            candidates.Add(wanted * multiple);
        }

        candidates.AddRange(Usual.Where(rate => rate > wanted));
        candidates.AddRange(Usual.Where(rate => rate < wanted).Reverse());
        foreach (var rate in candidates)
        {
            if (isSupported(rate))
            {
                return rate;
            }
        }

        return null;
    }
}
