using System.Numerics;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Finds which frequencies a short piece of sound is made of (a radix-2 fast Fourier transform).
/// Not thread-safe: every thread needs its own.
/// </summary>
internal sealed class FourierTransform
{
    private readonly float[] _window;
    private readonly float _scale;
    private readonly int[] _reversed;
    private readonly float[] _cosines;
    private readonly float[] _sines;
    private readonly float[] _real;
    private readonly float[] _imaginary;

    /// <summary>Initializes a new instance of the <see cref="FourierTransform"/> class.</summary>
    /// <param name="size">The number of samples to look at; a power of two.</param>
    public FourierTransform(int size)
    {
        if (!BitOperations.IsPow2(size) || size < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The size must be a power of two.");
        }

        Size = size;
        _real = new float[size];
        _imaginary = new float[size];
        _reversed = new int[size];
        _window = new float[size];
        _cosines = new float[size / 2];
        _sines = new float[size / 2];

        var bits = BitOperations.Log2((uint)size);
        for (var i = 0; i < size; i++)
        {
            _reversed[i] = (_reversed[i >> 1] >> 1) | ((i & 1) << (bits - 1));

            // A Hann window: fading the ends keeps a loud tone from smearing over the other frequencies.
            _window[i] = (float)(0.5 - (0.5 * Math.Cos(2 * Math.PI * i / size)));
        }

        for (var i = 0; i < size / 2; i++)
        {
            _cosines[i] = (float)Math.Cos(2 * Math.PI * i / size);
            _sines[i] = (float)-Math.Sin(2 * Math.PI * i / size);
        }

        // Makes a full-scale tone come out as 1.
        var gain = _window.Sum() / 2;
        _scale = 1 / (gain * gain);
    }

    /// <summary>Gets the number of samples looked at.</summary>
    public int Size { get; }

    /// <summary>Measures how strong each frequency is.</summary>
    /// <param name="samples">The samples; <see cref="Size"/> of them.</param>
    /// <param name="powers">Gets the power of the lower half of the frequencies, evenly spaced from 0.</param>
    public void Measure(ReadOnlySpan<float> samples, Span<float> powers)
    {
        for (var i = 0; i < Size; i++)
        {
            _real[_reversed[i]] = samples[i] * _window[i];
        }

        Array.Clear(_imaginary);
        for (var half = 1; half < Size; half *= 2)
        {
            Combine(half);
        }

        for (var i = 0; i < powers.Length; i++)
        {
            powers[i] = ((_real[i] * _real[i]) + (_imaginary[i] * _imaginary[i])) * _scale;
        }
    }

    // Joins the spectra of neighbouring pieces into spectra of pieces twice as long.
    private void Combine(int half)
    {
        var step = Size / (half * 2);
        for (var start = 0; start < Size; start += half * 2)
        {
            for (var i = 0; i < half; i++)
            {
                var (cosine, sine) = (_cosines[i * step], _sines[i * step]);
                var (low, high) = (start + i, start + i + half);
                var real = (_real[high] * cosine) - (_imaginary[high] * sine);
                var imaginary = (_real[high] * sine) + (_imaginary[high] * cosine);
                _real[high] = _real[low] - real;
                _imaginary[high] = _imaginary[low] - imaginary;
                _real[low] += real;
                _imaginary[low] += imaginary;
            }
        }
    }
}
