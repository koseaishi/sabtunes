namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Lets only low or only high sounds through (a second-order Butterworth filter). Samples go in one at a time.
/// </summary>
internal struct BandFilter
{
    // The flattest response without a bump at the edge.
    private const double Quality = 0.70710678118654752;

    // Files with few samples per second have no sound above half of that, where the filter would be unstable.
    private const double HighestShareOfRate = 0.45;

    private readonly double _b0;
    private readonly double _b1;
    private readonly double _a1;
    private readonly double _a2;
    private double _state1;
    private double _state2;

    private BandFilter(double b0, double b1, double a1, double a2)
    {
        _b0 = b0;
        _b1 = b1;
        _a1 = a1;
        _a2 = a2;
    }

    /// <summary>Creates a filter that keeps what is below a frequency.</summary>
    /// <param name="frequency">The frequency in hertz.</param>
    /// <param name="sampleRate">The samples per second.</param>
    /// <returns>The filter.</returns>
    public static BandFilter KeepBelow(double frequency, int sampleRate)
    {
        var (cosine, alpha) = Prepare(frequency, sampleRate);
        var scale = 1 / (1 + alpha);
        return new((1 - cosine) / 2 * scale, (1 - cosine) * scale, -2 * cosine * scale, (1 - alpha) * scale);
    }

    /// <summary>Creates a filter that keeps what is above a frequency.</summary>
    /// <param name="frequency">The frequency in hertz.</param>
    /// <param name="sampleRate">The samples per second.</param>
    /// <returns>The filter.</returns>
    public static BandFilter KeepAbove(double frequency, int sampleRate)
    {
        var (cosine, alpha) = Prepare(frequency, sampleRate);
        var scale = 1 / (1 + alpha);
        return new((1 + cosine) / 2 * scale, -(1 + cosine) * scale, -2 * cosine * scale, (1 - alpha) * scale);
    }

    /// <summary>Filters the next sample.</summary>
    /// <param name="sample">The sample.</param>
    /// <returns>What is left of it.</returns>
    public double Next(double sample)
    {
        // The first and last input weights of these two filters are the same.
        var result = (_b0 * sample) + _state1;
        _state1 = (_b1 * sample) - (_a1 * result) + _state2;
        _state2 = (_b0 * sample) - (_a2 * result);
        return result;
    }

    private static (double Cosine, double Alpha) Prepare(double frequency, int sampleRate)
    {
        var angle = 2 * Math.PI * Math.Min(frequency / sampleRate, HighestShareOfRate);
        return (Math.Cos(angle), Math.Sin(angle) / (2 * Quality));
    }
}
