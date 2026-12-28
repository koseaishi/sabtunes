namespace Sabtunes.App.Controls;

/// <summary>
/// Works out which groups of a list are named beside its scroll bar, and where.
/// </summary>
internal static class GuideMarks
{
    /// <summary>Places the names of the groups. Those that would overlap others are left out, always the same ones.</summary>
    /// <param name="heights">Every group's height, in order.</param>
    /// <param name="current">The group at the top of the visible area.</param>
    /// <param name="scrolledPast">How much of that group is above the visible area.</param>
    /// <param name="thumbTop">Where the scroll bar's thumb starts, from the top of the bar.</param>
    /// <param name="barLength">The bar's length.</param>
    /// <param name="spacing">The least distance between two names.</param>
    /// <returns>The marks from top to bottom.</returns>
    public static IReadOnlyList<GuideMark> Place(
        IReadOnlyList<double> heights, int current, double scrolledPast, double thumbTop, double barLength, double spacing)
    {
        var starts = new double[heights.Count];
        var total = 0d;
        for (var i = 0; i < heights.Count; i++)
        {
            starts[i] = total;
            total += heights[i];
        }

        var position = starts[current] + Math.Clamp(scrolledPast, 0, heights[current]);
        var marks = new List<GuideMark>();
        var lastKept = double.NegativeInfinity;
        for (var i = 0; i < heights.Count; i++)
        {
            // Chosen by where they are in the whole list, or names would come and go while scrolling.
            var fixedPlace = total > 0 ? starts[i] / total * barLength : 0;
            if (fixedPlace - lastKept >= spacing)
            {
                lastKept = fixedPlace;
                marks.Add(new GuideMark(i, FindPlace(starts[i])));
            }
        }

        return marks;

        // The thumb stops its own length before the end of the bar. Measured from the thumb, both ends and the current
        // place are always right.
        double FindPlace(double start) => start <= position
            ? position > 0 ? thumbTop * start / position : 0
            : thumbTop + ((barLength - thumbTop) * (start - position) / (total - position));
    }
}
