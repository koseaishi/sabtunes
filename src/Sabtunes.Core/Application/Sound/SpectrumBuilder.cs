namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Measures an <see cref="AudioSpectrum"/> from samples that arrive piece by piece, so a long mix is never in memory
/// as a whole.
/// </summary>
/// <remarks>
/// Bass needs a long look to tell notes apart, treble a short one to tell beats apart. So the same small transform runs
/// on the sound at its full rate, half of it and so on, and each row is read where it is sharpest.
/// </remarks>
internal sealed class SpectrumBuilder
{
    private const int ChannelCount = 2;
    private const int TransformSize = 2048;
    private const int BinCount = TransformSize / 2;
    private const int BinsPerTechnicalRow = BinCount / AudioSpectrum.TechnicalRowCount;

    private const double ColumnsPerSecond = 60;

    // Ten minutes at full detail. Longer songs get fewer columns per second.
    private const int MostColumns = 36000;

    // Columns measured at once: enough to keep several threads busy. In long songs each covers more sound, so fewer
    // are kept waiting for each other.
    private const int LargestBatch = 512;
    private const int SmallestBatch = 8;
    private const double SamplesPerBatch = 1 << 20;

    // Music gets weaker towards the top; this much per octave brings its high sounds level with the rest.
    private const double LiftPerOctave = 3;
    private const int OctavesWithoutLift = 3;

    private static readonly double[] Lifts = Enumerable.Range(0, MusicalScale.RowCount)
        .Select(row => Math.Max(0, ((double)row / MusicalScale.RowsPerOctave) - OctavesWithoutLift) * LiftPerOctave)
        .ToArray();

    private readonly int _sampleRate;
    private readonly int _columnCount;
    private readonly double _framesPerColumn;
    private readonly int _batchSize;

    private readonly SampleWindow[] _windows;
    private readonly HalfRateFilter[] _filters;
    private readonly RowSource[][] _rows;

    private readonly byte[] _musical;
    private readonly byte[] _technical;

    private readonly ParallelOptions _parallel = new() { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };

    private float[] _mono = [];
    private int _finished;

    /// <summary>Initializes a new instance of the <see cref="SpectrumBuilder"/> class.</summary>
    /// <param name="sampleRate">The samples per second.</param>
    /// <param name="length">The length of the song.</param>
    public SpectrumBuilder(int sampleRate, TimeSpan length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);

        _sampleRate = sampleRate;
        _columnCount = (int)Math.Clamp(length.TotalSeconds * ColumnsPerSecond, 1, MostColumns);
        _framesPerColumn = Math.Max(1, length.TotalSeconds * sampleRate / _columnCount);
        _batchSize = (int)Math.Clamp(SamplesPerBatch / _framesPerColumn, SmallestBatch, LargestBatch);

        _windows = Enumerable.Range(0, RowSource.SpectrumCount).Select(_ => new SampleWindow(TransformSize)).ToArray();
        _filters = _windows.Zip(_windows.Skip(1), (source, target) => new HalfRateFilter(source, target)).ToArray();
        _rows = Enumerable.Range(0, RowSource.SpectrumCount)
            .Select(spectrum => RowSource.FindFor(spectrum, sampleRate, TransformSize))
            .ToArray();

        _musical = new byte[_columnCount * MusicalScale.RowCount];
        _technical = new byte[_columnCount * AudioSpectrum.TechnicalRowCount];
    }

    /// <summary>Adds the next samples.</summary>
    /// <param name="stereo">Left and right in turn.</param>
    public void Append(ReadOnlySpan<float> stereo)
    {
        var count = stereo.Length / ChannelCount;
        if (_mono.Length < count)
        {
            _mono = new float[count];
        }

        for (var i = 0; i < count; i++)
        {
            _mono[i] = (stereo[i * ChannelCount] + stereo[(i * ChannelCount) + 1]) / ChannelCount;
        }

        AppendMono(_mono.AsSpan(0, count), _batchSize);
    }

    /// <summary>Gets what was measured. What is missing of the song counts as silence.</summary>
    /// <param name="cancellationToken">Stops the work, which is long when much is missing.</param>
    /// <returns>The spectrum.</returns>
    public AudioSpectrum Build(CancellationToken cancellationToken)
    {
        var silence = new float[_sampleRate];
        while (_finished < _columnCount)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendMono(silence, smallestBatch: 1);
        }

        return AudioSpectrum.Create(_sampleRate, _sampleRate / _framesPerColumn, _musical, _technical);
    }

    private void AppendMono(ReadOnlySpan<float> samples, int smallestBatch)
    {
        _windows[0].Append(samples);
        foreach (var filter in _filters)
        {
            filter.Advance();
        }

        var ready = _finished;
        while (ready < _columnCount && IsReady(ready))
        {
            ready++;
        }

        if (ready - _finished < smallestBatch && ready < _columnCount)
        {
            return;
        }

        Parallel.For(_finished, ready, _parallel, () => new Workspace(), (column, _, work) => MeasureColumn(column, work), _ => { });
        _finished = ready;
        for (var spectrum = 0; spectrum < _windows.Length; spectrum++)
        {
            // The filters still look a little back from the end, which is further on than the next column begins.
            var next = Math.Min(StartOf(_finished, spectrum), _windows[spectrum].End - TransformSize);
            _windows[spectrum].DropBefore(next);
        }
    }

    private bool IsReady(int column)
    {
        for (var spectrum = 0; spectrum < _windows.Length; spectrum++)
        {
            if (StartOf(column, spectrum) + TransformSize > _windows[spectrum].End)
            {
                return false;
            }
        }

        return true;
    }

    // The first sample a column looks at, so that the column's moment is in the middle.
    private long StartOf(int column, int spectrum) =>
        (long)(column * _framesPerColumn / (1 << spectrum)) - (TransformSize / 2);

    private Workspace MeasureColumn(int column, Workspace work)
    {
        Array.Clear(work.RowPowers);
        for (var spectrum = 0; spectrum < _windows.Length; spectrum++)
        {
            work.Transform.Measure(_windows[spectrum].Slice(StartOf(column, spectrum), TransformSize), work.Powers);
            foreach (var source in _rows[spectrum])
            {
                work.RowPowers[source.Row] += source.Read(work.Powers);
            }

            // The technical picture reaches all the way up, which only the full rate does.
            if (spectrum == 0)
            {
                MeasureTechnical(column, work);
            }
        }

        var musical = _musical.AsSpan(column * MusicalScale.RowCount, MusicalScale.RowCount);
        for (var row = 0; row < musical.Length; row++)
        {
            musical[row] = AudioSpectrum.Pack(work.RowPowers[row], Lifts[row]);
        }

        return work;
    }

    private void MeasureTechnical(int column, Workspace work)
    {
        var technical = _technical.AsSpan(column * AudioSpectrum.TechnicalRowCount, AudioSpectrum.TechnicalRowCount);
        for (var row = 0; row < technical.Length; row++)
        {
            var power = 0d;
            foreach (var part in work.Powers.AsSpan(row * BinsPerTechnicalRow, BinsPerTechnicalRow))
            {
                power += part;
            }

            technical[row] = AudioSpectrum.Pack(power / BinsPerTechnicalRow, 0);
        }
    }

    // What one thread needs to itself.
    private sealed class Workspace
    {
        public FourierTransform Transform { get; } = new(TransformSize);

        public float[] Powers { get; } = new float[BinCount];

        public float[] RowPowers { get; } = new float[MusicalScale.RowCount];
    }
}
