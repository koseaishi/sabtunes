namespace Sabtunes.App.Controls;

/// <summary>
/// How far apart covers may be when the width left over in a row is shared out between them.
/// </summary>
internal static class TileGaps
{
    /// <summary>The largest gap, in pixels. Beyond it a few covers look lost, and are better kept together on the left.</summary>
    public const double Largest = 24;

    /// <summary>Finds the gap before, between and after the tiles of a full row.</summary>
    /// <param name="width">The width of the row.</param>
    /// <param name="tileWidth">The width of a tile.</param>
    /// <returns>The gap, or 0 when it would be too large.</returns>
    public static double Find(double width, double tileWidth)
    {
        if (tileWidth <= 0 || width < tileWidth || !double.IsFinite(width))
        {
            return 0;
        }

        var columns = Math.Floor(width / tileWidth);
        var gap = (width - (columns * tileWidth)) / (columns + 1);
        return gap > Largest ? 0 : gap;
    }
}
