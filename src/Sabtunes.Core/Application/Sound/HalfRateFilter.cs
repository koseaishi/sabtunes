namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Makes sound with half as many samples per second. What is left covers the lower half of the frequencies, and the
/// same number of samples then covers twice the time, which is what telling bass notes apart takes.
/// </summary>
internal sealed class HalfRateFilter
{
    /// <summary>How many samples on either side of a sample are needed to work it out.</summary>
    public const int Reach = 11;

    private static readonly float[] Weights = BuildWeights();

    private readonly SampleWindow _source;
    private readonly SampleWindow _target;
    private float[] _buffer = [];

    /// <summary>Initializes a new instance of the <see cref="HalfRateFilter"/> class.</summary>
    /// <param name="source">Where the samples come from.</param>
    /// <param name="target">Where half as many go.</param>
    public HalfRateFilter(SampleWindow source, SampleWindow target)
    {
        _source = source;
        _target = target;
    }

    /// <summary>Works out every sample the source has enough for.</summary>
    public void Advance()
    {
        var first = _target.End;
        var count = (int)Math.Max(0, ((_source.End - Reach + 1) / 2) - first);
        if (_buffer.Length < count)
        {
            _buffer = new float[count];
        }

        for (var i = 0; i < count; i++)
        {
            var around = _source.Slice(((first + i) * 2) - Reach, Weights.Length);
            var sum = 0f;
            for (var j = 0; j < Weights.Length; j++)
            {
                sum += around[j] * Weights[j];
            }

            _buffer[i] = sum;
        }

        _target.Append(_buffer.AsSpan(0, count));
    }

    // A windowed sinc that cuts at a quarter of the sample rate.
    private static float[] BuildWeights()
    {
        var weights = new double[(Reach * 2) + 1];
        for (var i = 0; i < weights.Length; i++)
        {
            var distance = i - Reach;
            var sinc = distance == 0 ? 0.5 : Math.Sin(Math.PI * distance / 2) / (Math.PI * distance);
            weights[i] = sinc * (0.5 + (0.5 * Math.Cos(Math.PI * distance / (Reach + 1))));
        }

        var sum = weights.Sum();
        return weights.Select(weight => (float)(weight / sum)).ToArray();
    }
}
