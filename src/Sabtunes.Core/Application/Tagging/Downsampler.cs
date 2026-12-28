using System.Numerics.Tensors;

namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// Converts sound to the sample rate the tag model listens at.
/// </summary>
internal sealed class Downsampler
{
    /// <summary>The samples per second that come out.</summary>
    public const int TargetRate = 16000;

    // How far the filter reaches, in waves of the highest frequency kept. More is cleaner and slower.
    private const int Reach = 64;

    // The part of the possible frequencies that is kept, which leaves the filter room to fade out.
    private const double KeptShare = 0.99;

    private readonly int _up;
    private readonly int _down;
    private readonly int _halfWidth;
    private readonly float[][] _filters;

    /// <summary>Initializes a new instance of the <see cref="Downsampler"/> class.</summary>
    /// <param name="sourceRate">The samples per second that go in.</param>
    public Downsampler(int sourceRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceRate);

        var divisor = FindDivisor(sourceRate, TargetRate);
        _up = TargetRate / divisor;
        _down = sourceRate / divisor;
        var cutoff = KeptShare * Math.Min(1, (double)TargetRate / sourceRate);
        _halfWidth = (int)Math.Ceiling(Reach / cutoff);

        // New samples lie at only a few different places between the old ones, each with its own weights.
        _filters = Enumerable.Range(0, _up).Select(phase => CreateFilter((double)phase / _up, cutoff)).ToArray();
    }

    /// <summary>Converts a piece of sound.</summary>
    /// <param name="mono">The samples.</param>
    /// <returns>The same sound at <see cref="TargetRate"/>.</returns>
    public float[] Convert(ReadOnlySpan<float> mono)
    {
        var result = new float[(long)mono.Length * _up / _down];
        for (var i = 0; i < result.Length; i++)
        {
            var place = (long)i * _down;
            var first = (int)(place / _up) - _halfWidth;
            var filter = _filters[place % _up];

            // At the ends the filter reaches past the sound, where it is silent.
            var from = Math.Max(0, -first);
            var length = Math.Min(filter.Length, mono.Length - first) - from;
            result[i] = TensorPrimitives.Dot(mono.Slice(first + from, length), filter.AsSpan(from, length));
        }

        return result;
    }

    private static int FindDivisor(int first, int second) => second == 0 ? first : FindDivisor(second, first % second);

    // A low-pass filter around a place between two samples: a sinc that is faded out at its ends.
    private float[] CreateFilter(double offset, double cutoff)
    {
        var filter = new double[(2 * _halfWidth) + 1];
        for (var tap = 0; tap < filter.Length; tap++)
        {
            var distance = tap - _halfWidth - offset;
            var angle = Math.PI * distance * cutoff;
            var fade = Math.Pow(Math.Cos(Math.PI * distance / (2 * (_halfWidth + 1))), 2);
            filter[tap] = fade * (angle == 0 ? 1 : Math.Sin(angle) / angle);
        }

        var sum = filter.Sum();
        return filter.Select(weight => (float)(weight / sum)).ToArray();
    }
}
