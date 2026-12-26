namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Measures a <see cref="Waveform"/> from samples that arrive piece by piece.
/// </summary>
internal sealed class WaveformBuilder
{
    private const int StereoChannels = 2;

    // Fine enough for a peak to belong to one moment. The finished waveform has fewer.
    private const int SlicesPerSecond = 200;

    private const double BassLimit = 200;
    private const double TrebleLimit = 2500;

    private readonly int _sampleRate;
    private readonly List<byte>[] _levels = Enum.GetValues<SoundChannel>().Select(_ => new List<byte>()).ToArray();

    private BandFilter _bass;
    private BandFilter _middleAboveBass;
    private BandFilter _middleBelowTreble;
    private BandFilter _treble;

    private long _frame;
    private long _sliceEnd;
    private int _framesInSlice;
    private float _leftPeak;
    private float _rightPeak;
    private double _loudnessSum;
    private double _bassSum;
    private double _middleSum;
    private double _trebleSum;

    /// <summary>Initializes a new instance of the <see cref="WaveformBuilder"/> class.</summary>
    /// <param name="sampleRate">The samples per second.</param>
    public WaveformBuilder(int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);

        _sampleRate = sampleRate;
        _bass = BandFilter.KeepBelow(BassLimit, sampleRate);
        _middleAboveBass = BandFilter.KeepAbove(BassLimit, sampleRate);
        _middleBelowTreble = BandFilter.KeepBelow(TrebleLimit, sampleRate);
        _treble = BandFilter.KeepAbove(TrebleLimit, sampleRate);
        _sliceEnd = FindSliceEnd();
    }

    /// <summary>Adds the next samples.</summary>
    /// <param name="stereo">Left and right in turn.</param>
    public void Append(ReadOnlySpan<float> stereo)
    {
        for (var i = 0; i + 1 < stereo.Length; i += StereoChannels)
        {
            Measure(stereo[i], stereo[i + 1]);
            if (++_frame >= _sliceEnd)
            {
                FinishSlice();
            }
        }
    }

    /// <summary>Gets what was measured.</summary>
    /// <returns>The waveform.</returns>
    public Waveform Build()
    {
        if (_framesInSlice > 0)
        {
            FinishSlice();
        }

        return _levels[0].Count == 0 ? Waveform.Silence : new Waveform(_levels.Select(levels => levels.ToArray()).ToArray()).Shrink();
    }

    private void Measure(float left, float right)
    {
        var middle = (left + right) / StereoChannels;
        var bass = _bass.Next(middle);
        var voices = _middleBelowTreble.Next(_middleAboveBass.Next(middle));
        var treble = _treble.Next(middle);

        _leftPeak = Math.Max(_leftPeak, Math.Abs(left));
        _rightPeak = Math.Max(_rightPeak, Math.Abs(right));
        _loudnessSum += ((left * left) + (right * right)) / StereoChannels;
        _bassSum += bass * bass;
        _middleSum += voices * voices;
        _trebleSum += treble * treble;
        _framesInSlice++;
    }

    private void FinishSlice()
    {
        Add(SoundChannel.Peak, Math.Max(_leftPeak, _rightPeak));
        Add(SoundChannel.Left, _leftPeak);
        Add(SoundChannel.Right, _rightPeak);
        Add(SoundChannel.Loudness, Average(_loudnessSum));
        Add(SoundChannel.Bass, Average(_bassSum));
        Add(SoundChannel.Middle, Average(_middleSum));
        Add(SoundChannel.Treble, Average(_trebleSum));

        _leftPeak = _rightPeak = 0;
        _loudnessSum = _bassSum = _middleSum = _trebleSum = 0;
        _framesInSlice = 0;
        _sliceEnd = FindSliceEnd();
    }

    // Worked out from the start each time: a slice is not a whole number of samples, and the rest would add up.
    private long FindSliceEnd() => (_levels[0].Count + 1L) * _sampleRate / SlicesPerSecond;

    private double Average(double sum) => Math.Sqrt(sum / _framesInSlice);

    private void Add(SoundChannel channel, double level) => _levels[(int)channel].Add(Waveform.Pack(level));
}
