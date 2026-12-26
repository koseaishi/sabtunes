namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// How strong every frequency of a song is at every moment. Strengths are stored as bytes: 0 is
/// <see cref="LowestDecibels"/>, 255 is <see cref="HighestDecibels"/>.
/// </summary>
public sealed class AudioSpectrum
{
    /// <summary>The number of evenly spaced rows of the technical picture.</summary>
    public const int TechnicalRowCount = 256;

    /// <summary>The weakest strength that can be told from silence.</summary>
    public const double LowestDecibels = -110;

    /// <summary>The highest strength. Above full scale, as the musical picture lifts high sounds.</summary>
    public const double HighestDecibels = 10;

    // Of each picture, how much is weaker than its brightest colour.
    private const double MusicalShareBelowTop = 0.998;
    private const double TechnicalShareBelowTop = 0.9995;

    /// <summary>Initializes a new instance of the <see cref="AudioSpectrum"/> class.</summary>
    /// <param name="sampleRate">The samples per second.</param>
    /// <param name="columnsPerSecond">The columns per second of the detailed pictures.</param>
    /// <param name="musical">The musical picture.</param>
    /// <param name="technical">The technical picture.</param>
    internal AudioSpectrum(int sampleRate, double columnsPerSecond, SpectrumPicture musical, SpectrumPicture technical)
    {
        SampleRate = sampleRate;
        ColumnsPerSecond = columnsPerSecond;
        Musical = musical;
        Technical = technical;
    }

    /// <summary>Gets the samples per second of the song. Its sound reaches up to half of that.</summary>
    public int SampleRate { get; }

    /// <summary>Gets the columns per second of <see cref="SpectrumPicture.Detail"/>. Fewer for very long songs.</summary>
    public double ColumnsPerSecond { get; }

    /// <summary>Gets the picture with the rows of <see cref="MusicalScale"/>.</summary>
    public SpectrumPicture Musical { get; }

    /// <summary>Gets the picture with <see cref="TechnicalRowCount"/> evenly spaced rows.</summary>
    public SpectrumPicture Technical { get; }

    /// <summary>Puts measured pictures together.</summary>
    /// <param name="sampleRate">The samples per second.</param>
    /// <param name="columnsPerSecond">The columns per second.</param>
    /// <param name="musical">The strengths of the musical picture.</param>
    /// <param name="technical">The strengths of the technical picture.</param>
    /// <returns>The spectrum.</returns>
    public static AudioSpectrum Create(int sampleRate, double columnsPerSecond, byte[] musical, byte[] technical) => new(
        sampleRate,
        columnsPerSecond,
        new SpectrumPicture(MusicalScale.RowCount, musical, MusicalShareBelowTop),
        new SpectrumPicture(TechnicalRowCount, technical, TechnicalShareBelowTop));

    /// <summary>Converts decibels to the steps the strengths are stored in.</summary>
    /// <param name="decibels">A difference in decibels.</param>
    /// <returns>The difference in steps.</returns>
    public static double ToSteps(double decibels) => decibels / (HighestDecibels - LowestDecibels) * byte.MaxValue;

    /// <summary>Packs a power into a byte.</summary>
    /// <param name="power">The power; 1 is full scale.</param>
    /// <param name="liftDecibels">Decibels to add.</param>
    /// <returns>The byte.</returns>
    internal static byte Pack(double power, double liftDecibels)
    {
        // Silence is not lifted, or it would show as faint high sounds.
        var decibels = Decibels.FromLevel(Math.Sqrt(power));
        return decibels <= LowestDecibels
            ? (byte)0
            : (byte)Math.Round(Math.Clamp(ToSteps(decibels + liftDecibels - LowestDecibels), 0, byte.MaxValue));
    }
}
