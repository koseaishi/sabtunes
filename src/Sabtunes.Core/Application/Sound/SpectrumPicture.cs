namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// One picture of a song's frequencies: column after column, each with its bottom row first. Strengths are stored in the
/// steps of <see cref="AudioSpectrum.ToSteps"/>, with 0 for silence.
/// </summary>
public sealed class SpectrumPicture
{
    private const int MostOverviewColumns = 2000;

    private readonly byte[] _detail;
    private readonly byte[] _overview;

    /// <summary>Initializes a new instance of the <see cref="SpectrumPicture"/> class.</summary>
    /// <param name="rowCount">The rows of every column.</param>
    /// <param name="detail">Every measured column.</param>
    /// <param name="shareBelowTop">How much of the picture is weaker than what is drawn brightest.</param>
    internal SpectrumPicture(int rowCount, byte[] detail, double shareBelowTop)
    {
        if (detail.Length == 0 || detail.Length % rowCount != 0)
        {
            throw new ArgumentException("The picture needs whole columns, and at least one.", nameof(detail));
        }

        RowCount = rowCount;
        _detail = detail;
        _overview = CreateOverview(detail, rowCount);
        Top = FindTop(_overview, shareBelowTop);
    }

    /// <summary>Gets the number of rows.</summary>
    public int RowCount { get; }

    /// <summary>Gets every measured column, to look at closely.</summary>
    public ReadOnlySpan<byte> Detail => _detail;

    /// <summary>Gets few enough columns to show the whole song.</summary>
    public ReadOnlySpan<byte> Overview => _overview;

    /// <summary>Gets the strength to draw brightest.</summary>
    public byte Top { get; }

    private static byte[] CreateOverview(byte[] detail, int rowCount)
    {
        var columnCount = detail.Length / rowCount;
        var overviewCount = Math.Min(columnCount, MostOverviewColumns);
        if (overviewCount == columnCount)
        {
            return detail;
        }

        var overview = new byte[overviewCount * rowCount];
        var sums = new int[rowCount];
        for (var column = 0; column < overviewCount; column++)
        {
            var from = (int)((long)column * columnCount / overviewCount);
            var to = (int)((column + 1L) * columnCount / overviewCount);
            Array.Clear(sums);
            for (var source = from; source < to; source++)
            {
                var strengths = detail.AsSpan(source * rowCount, rowCount);
                for (var row = 0; row < rowCount; row++)
                {
                    sums[row] += strengths[row];
                }
            }

            for (var row = 0; row < rowCount; row++)
            {
                overview[(column * rowCount) + row] = (byte)(sums[row] / (to - from));
            }
        }

        return overview;
    }

    // Not the very strongest: one loud click would leave the rest of the song dark.
    private static byte FindTop(byte[] strengths, double share)
    {
        // A song that is all but silent stays dark instead of having its noise drawn as music.
        const double QuietestTop = -60;

        var counts = new int[byte.MaxValue + 1];
        foreach (var strength in strengths)
        {
            counts[strength]++;
        }

        var left = (int)(strengths.Length * (1 - share));
        var top = byte.MaxValue;
        while (top > 0 && (left -= counts[top]) >= 0)
        {
            top--;
        }

        return Math.Max(top, (byte)AudioSpectrum.ToSteps(QuietestTop - AudioSpectrum.LowestDecibels));
    }
}
