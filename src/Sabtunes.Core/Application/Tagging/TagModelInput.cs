using System.Numerics.Tensors;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// Prepares sound the way the tag model was taught with: patches of two seconds, as the strength of 96 frequency bands.
/// Not thread-safe: every thread needs its own.
/// </summary>
/// <remarks>
/// The numbers are those of Essentia's TensorflowInputMusiCNN and must not be changed: with others the model still answers,
/// but wrongly.
/// </remarks>
public sealed class TagModelInput
{
    /// <summary>The number of moments in a patch.</summary>
    public const int PatchLength = 128;

    /// <summary>The number of frequency bands of a moment.</summary>
    public const int BandCount = 96;

    private const int FrameSize = 512;
    private const int FrameStep = 256;
    private const float PowerScale = 10000;

    // The mel scale after Slaney: even steps up to 1000 Hz, then even ratios.
    private const double HertzPerMel = 200.0 / 3;
    private const double RatioStart = 1000;
    private static readonly double RatioPerMel = Math.Log(6.4) / 27;

    private static readonly float[][] BandWeights = CreateBandWeights();

    private readonly FourierTransform _transform = new(FrameSize);
    private readonly float[] _powers = new float[(FrameSize / 2) + 1];

    /// <summary>Cuts sound into patches.</summary>
    /// <param name="mono">The samples.</param>
    /// <param name="sampleRate">How many of them there are per second.</param>
    /// <returns>The patches one after the other, each moment by moment. What does not fill a patch is left out.</returns>
    public float[] CreatePatches(ReadOnlySpan<float> mono, int sampleRate)
    {
        var samples = new Downsampler(sampleRate).Convert(mono);
        var frameCount = samples.Length < FrameSize ? 0 : ((samples.Length - FrameSize) / FrameStep) + 1;
        var patches = new float[frameCount / PatchLength * PatchLength * BandCount];
        for (var frame = 0; frame < patches.Length / BandCount; frame++)
        {
            _transform.Measure(samples.AsSpan(frame * FrameStep, FrameSize), _powers);
            Fill(patches.AsSpan(frame * BandCount, BandCount));
        }

        return patches;
    }

    private static double ToHertz(double mel) => mel * HertzPerMel < RatioStart
        ? mel * HertzPerMel
        : RatioStart * Math.Exp(RatioPerMel * (mel - (RatioStart / HertzPerMel)));

    // Overlapping triangles: each band is strongest in its middle, where its neighbours end.
    private static float[][] CreateBandWeights()
    {
        const double Nyquist = Downsampler.TargetRate / 2.0;
        var highestMel = (RatioStart / HertzPerMel) + (Math.Log(Nyquist / RatioStart) / RatioPerMel);
        var edges = Enumerable.Range(0, BandCount + 2).Select(edge => ToHertz(highestMel * edge / (BandCount + 1))).ToArray();
        return Enumerable.Range(0, BandCount)
            .Select(band => Enumerable.Range(0, (FrameSize / 2) + 1)
                .Select(bin => WeightOf(bin * (double)Downsampler.TargetRate / FrameSize, edges[band], edges[band + 1], edges[band + 2]))
                .ToArray())
            .ToArray();
    }

    private static float WeightOf(double frequency, double low, double middle, double high)
    {
        var height = Math.Min((frequency - low) / (middle - low), (high - frequency) / (high - middle));
        return (float)(Math.Max(0, height) * 2 / (high - low));
    }

    private void Fill(Span<float> bands)
    {
        // The transform makes a full-scale tone 1; the model expects the plain sum.
        const float Unscaled = FrameSize * FrameSize / 16f;
        for (var band = 0; band < BandCount; band++)
        {
            var sum = TensorPrimitives.Dot<float>(_powers, BandWeights[band]);
            bands[band] = MathF.Log10(1 + (PowerScale * Unscaled * sum));
        }
    }
}
