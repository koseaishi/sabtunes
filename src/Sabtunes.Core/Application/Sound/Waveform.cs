namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// How loud a song is from start to end, in slices of equal length.
/// </summary>
public sealed class Waveform
{
    /// <summary>The most slices a song has: more than fit side by side on a screen.</summary>
    public const int MostSlices = 4000;

    private readonly byte[][] _levels;

    /// <summary>Initializes a new instance of the <see cref="Waveform"/> class.</summary>
    /// <param name="levels">The packed levels of each <see cref="SoundChannel"/>, all equally long.</param>
    public Waveform(byte[][] levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if (levels.Length != ChannelCount || levels[0].Length == 0 || levels.Any(channel => channel.Length != levels[0].Length))
        {
            throw new ArgumentException("Every channel needs equally many levels, and at least one.", nameof(levels));
        }

        _levels = levels;
    }

    /// <summary>Gets the number of channels.</summary>
    public static int ChannelCount { get; } = Enum.GetValues<SoundChannel>().Length;

    /// <summary>Gets a song without any sound.</summary>
    public static Waveform Silence { get; } = new(Enumerable.Range(0, ChannelCount).Select(_ => new byte[1]).ToArray());

    /// <summary>Gets the number of slices.</summary>
    public int SliceCount => _levels[0].Length;

    /// <summary>Gets the packed levels of a channel.</summary>
    /// <param name="channel">What to look at.</param>
    /// <returns>A level for every slice.</returns>
    public ReadOnlySpan<byte> GetPackedLevels(SoundChannel channel) => _levels[(int)channel];

    /// <summary>Squeezes the song into fewer columns: the highest peak in each, or the average of what is an average.</summary>
    /// <param name="channel">What to look at.</param>
    /// <param name="columnCount">The number of columns.</param>
    /// <returns>The level of each column, from 0 to 1.</returns>
    public float[] Fold(SoundChannel channel, int columnCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columnCount);

        var levels = _levels[(int)channel];
        var columns = new float[columnCount];
        for (var column = 0; column < columnCount; column++)
        {
            var start = (int)((long)column * levels.Length / columnCount);
            var end = Math.Max(start + 1, (int)((column + 1L) * levels.Length / columnCount));
            var slices = levels.AsSpan(start, end - start);
            columns[column] = channel == SoundChannel.Peak ? FindPeak(slices) : FindAverage(slices);
        }

        return columns;
    }

    /// <summary>Leaves out what no screen can show.</summary>
    /// <returns>The same song in at most <see cref="MostSlices"/> slices.</returns>
    internal Waveform Shrink() => SliceCount <= MostSlices
        ? this
        : new Waveform(Enum.GetValues<SoundChannel>()
            .Select(channel => Array.ConvertAll(Fold(channel, MostSlices), level => Pack(level)))
            .ToArray());

    /// <summary>Packs a level into a byte. The square root leaves more steps for quiet sounds.</summary>
    /// <param name="level">The level; anything above 1 becomes 1.</param>
    /// <returns>The byte.</returns>
    internal static byte Pack(double level) => (byte)Math.Round(Math.Sqrt(Math.Clamp(level, 0, 1)) * byte.MaxValue);

    private static float Unpack(byte packed)
    {
        var root = packed / (float)byte.MaxValue;
        return root * root;
    }

    private static float FindPeak(ReadOnlySpan<byte> slices)
    {
        byte peak = 0;
        foreach (var slice in slices)
        {
            peak = Math.Max(peak, slice);
        }

        return Unpack(peak);
    }

    private static float FindAverage(ReadOnlySpan<byte> slices)
    {
        var sum = 0.0;
        foreach (var slice in slices)
        {
            var level = Unpack(slice);
            sum += level * level;
        }

        return (float)Math.Sqrt(sum / slices.Length);
    }
}
