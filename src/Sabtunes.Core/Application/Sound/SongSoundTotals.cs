namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Adds up the spectra of a song's moments to a <see cref="SongSound"/>.
/// </summary>
internal sealed class SongSoundTotals
{
    private const int NoteCount = 12;
    private const double ConcertPitch = 440;

    // Below, neighbouring notes cannot be told apart; above are mostly overtones.
    private const double LowestNote = 200;
    private const double HighestNote = 2000;

    // Files with a higher sample rate hold sounds above this, which nobody hears.
    private const double HighestAudible = 20000;

    // Bands an equal part of an octave high, so a cymbal does not count more than a bass drum.
    private const int BandsPerOctave = 3;
    private const double LowestBand = 40;
    private const int BandCount = 27;

    // Quieter sounds coming and going are noise.
    private const double QuietestDecibels = -70;

    // How well each note fits a key, from its keynote on (Krumhansl and Kessler's listening tests).
    private static readonly double[] MajorProfile = [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88];
    private static readonly double[] MinorProfile = [6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17];

    private readonly double[] _octaves;
    private readonly int _audibleCount;
    private readonly int[] _bandOfBin;
    private readonly int[] _noteOfBin;

    private readonly double[] _notes = new double[NoteCount];
    private double[] _bands = new double[BandCount];
    private double[] _bandsBefore = new double[BandCount];

    private bool _hasBefore;
    private int _momentCount;
    private int _changeCount;
    private double _power;
    private double _strength;
    private double _strengthTimesOctave;
    private double _rises;

    /// <summary>Initializes a new instance of the <see cref="SongSoundTotals"/> class.</summary>
    /// <param name="binWidth">The hertz from one value of a spectrum to the next.</param>
    /// <param name="binCount">The number of values.</param>
    public SongSoundTotals(double binWidth, int binCount)
    {
        var frequencies = Enumerable.Range(0, binCount).Select(bin => bin * binWidth).ToArray();
        _octaves = frequencies.Select(frequency => Math.Log2(Math.Max(1, frequency))).ToArray();
        _audibleCount = frequencies.Count(frequency => frequency <= HighestAudible);
        _bandOfBin = frequencies.Select(BandOf).ToArray();
        _noteOfBin = frequencies.Select(NoteOf).ToArray();
    }

    /// <summary>Begins another piece, which does not go on from the one before.</summary>
    public void StartPiece() => _hasBefore = false;

    /// <summary>Adds the next moment.</summary>
    /// <param name="powers">Its spectrum.</param>
    public void Add(ReadOnlySpan<float> powers)
    {
        (_bands, _bandsBefore) = (_bandsBefore, _bands);
        Array.Clear(_bands);
        for (var bin = 1; bin < _audibleCount; bin++)
        {
            var power = (double)powers[bin];
            var strength = Math.Sqrt(power);
            _power += power;
            _strength += strength;
            _strengthTimesOctave += strength * _octaves[bin];
            if (_noteOfBin[bin] >= 0)
            {
                _notes[_noteOfBin[bin]] += strength;
            }

            if (_bandOfBin[bin] >= 0)
            {
                _bands[_bandOfBin[bin]] += power;
            }
        }

        for (var band = 0; band < BandCount; band++)
        {
            _bands[band] = ToDecibels(_bands[band]);
        }

        if (_hasBefore)
        {
            _rises += _bands.Zip(_bandsBefore, (now, before) => Math.Max(0, now - before)).Average();
            _changeCount++;
        }

        _hasBefore = true;
        _momentCount++;
    }

    /// <summary>Gets the result.</summary>
    /// <returns>It, or <see langword="null"/> when there was nothing to hear.</returns>
    public SongSound? ToSound()
    {
        if (_changeCount == 0 || ToDecibels(_power / _momentCount) <= QuietestDecibels)
        {
            return null;
        }

        return new SongSound(
            ToDecibels(_power / _momentCount),
            _strengthTimesOctave / _strength,
            _rises / _changeCount,
            BestFit(MajorProfile) - BestFit(MinorProfile));
    }

    private static double ToDecibels(double power) => Math.Max(QuietestDecibels, 10 * Math.Log10(power + double.Epsilon));

    private static int BandOf(double frequency)
    {
        var band = frequency < LowestBand ? -1 : (int)(Math.Log2(frequency / LowestBand) * BandsPerOctave);
        return band < BandCount ? band : -1;
    }

    private static int NoteOf(double frequency) => frequency is < LowestNote or > HighestNote
        ? -1
        : (int)Math.Round((Math.Log2(frequency / ConcertPitch) + NoteCount) * NoteCount) % NoteCount;

    // How well the notes fit the profile in the key they fit best: their correlation.
    private double BestFit(double[] profile)
    {
        var mean = _notes.Average();
        var profileMean = profile.Average();
        var spread = Math.Sqrt(_notes.Sum(note => Square(note - mean)) * profile.Sum(value => Square(value - profileMean)));
        return spread == 0
            ? 0
            : Enumerable.Range(0, NoteCount).Max(key => Enumerable.Range(0, NoteCount)
                .Sum(note => (_notes[(key + note) % NoteCount] - mean) * (profile[note] - profileMean)) / spread);
    }

    private static double Square(double value) => value * value;
}
