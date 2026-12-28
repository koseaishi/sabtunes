namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Measures the <see cref="SongSound"/> of a song from pieces of it.
/// </summary>
internal sealed class SongSoundMeter
{
    private const int TransformSize = 4096;

    // What the transform is made for. At higher rates it is longer, so a step stays about as long and notes as distinct.
    private const int HighestUsualRate = 64000;

    private readonly FourierTransform _transform;
    private readonly float[] _powers;
    private readonly SongSoundTotals _totals;

    private SongSoundMeter(int sampleRate)
    {
        _transform = new FourierTransform(FindTransformSize(sampleRate));
        _powers = new float[_transform.Size / 2];
        _totals = new SongSoundTotals((double)sampleRate / _transform.Size, _powers.Length);
    }

    /// <summary>Measures a song.</summary>
    /// <param name="pieces">Pieces of it.</param>
    /// <returns>The result, or <see langword="null"/> when there is nothing to hear.</returns>
    public static SongSound? Measure(SongPieces pieces)
    {
        var meter = new SongSoundMeter(pieces.SampleRate);
        foreach (var piece in pieces.Samples)
        {
            meter.Add(piece);
        }

        return meter._totals.ToSound();
    }

    private static int FindTransformSize(int sampleRate)
    {
        var size = TransformSize;
        for (var rate = sampleRate; rate > HighestUsualRate; rate /= 2)
        {
            size *= 2;
        }

        return size;
    }

    private void Add(ReadOnlySpan<float> mono)
    {
        _totals.StartPiece();
        for (var start = 0; start + _transform.Size <= mono.Length; start += _transform.Size / 2)
        {
            _transform.Measure(mono.Slice(start, _transform.Size), _powers);
            _totals.Add(_powers);
        }
    }
}
