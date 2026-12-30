using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.Controls;

/// <summary>
/// Reads from the audio picture how strong the deep, middle and high sounds are at one moment.
/// </summary>
internal static class SoundBands
{
    /// <summary>The number of bands.</summary>
    public const int Count = 3;

    // Weaker than the song's strongest sounds by this much counts as nothing.
    private const double RangeDecibels = 50;

    // In hertz. The drums and bass lie below the first, voices and most instruments between the two.
    private const double DeepBelow = 160;
    private const double HighAbove = 2500;

    private static readonly int[] Edges = [0, RowOf(DeepBelow), RowOf(HighAbove), MusicalScale.RowCount];

    /// <summary>Reads the bands.</summary>
    /// <param name="spectrum">The song's audio picture.</param>
    /// <param name="position">The moment.</param>
    /// <param name="strengths">Gets <see cref="Count"/> strengths from 0 to 1, deep sounds first.</param>
    public static void Read(AudioSpectrum spectrum, TimeSpan position, Span<double> strengths)
    {
        var picture = spectrum.Musical;
        var columnCount = picture.Detail.Length / picture.RowCount;
        var column = Math.Clamp((int)(position.TotalSeconds * spectrum.ColumnsPerSecond), 0, columnCount - 1);
        var rows = picture.Detail.Slice(column * picture.RowCount, picture.RowCount);
        var range = AudioSpectrum.ToSteps(RangeDecibels);
        for (var band = 0; band < Count; band++)
        {
            var sum = 0d;
            foreach (var row in rows[Edges[band]..Edges[band + 1]])
            {
                var strength = Math.Clamp((row - picture.Top + range) / range, 0, 1);
                sum += strength * strength;
            }

            // Squared, so that one strong note counts for more than the quiet rows around it.
            strengths[band] = Math.Sqrt(sum / (Edges[band + 1] - Edges[band]));
        }
    }

    private static int RowOf(double frequency) => (int)(MusicalScale.ShareOf(frequency) * MusicalScale.RowCount);
}
