using System.Windows;

namespace Sabtunes.App.Controls;

/// <summary>
/// How two peak bars become a triangle when the music pauses. They stretch up with wide tops and narrow feet, are
/// pulled off the ground towards the middle, and join: the left bar as the flat half of the triangle, the right one as
/// its tip.
/// </summary>
internal static class PauseMorph
{
    // When the bars are stretched, and when they are pulled up; at 1 they are the triangle.
    private const double StretchedAt = 0.35;
    private const double PulledUpAt = 0.68;

    // The poses are drawn for bars 3 wide and 1 apart. Stretching is counted from the corners of the bar, the rest from
    // the middle of the full height.
    private static readonly BarPose LeftStretch = new(new(-0.4, -3), new(0.5, -3), new(-0.8, 0), new(0, 0));
    private static readonly BarPose RightStretch = new(new(0.2, -1.5), new(0.7, -1.5), new(-0.2, 0), new(0.8, 0));

    private static readonly BarPose LeftPulledUp = new(new(0.2, -6), new(3.6, -6), new(2.8, 3.5), new(0, 3.5));
    private static readonly BarPose RightPulledUp = new(new(4.3, -4), new(7.4, -4), new(6.8, 1.5), new(4.2, 1.5));

    private static readonly BarPose LeftJoined = new(new(0, -4), new(3.5, -2), new(3.5, 2), new(0, 4));
    private static readonly BarPose RightJoined = new(new(3.5, -2), new(7, 0), new(7, 0), new(3.5, 2));

    /// <summary>Gets the left bar on its way.</summary>
    /// <param name="bar">The bar while music plays.</param>
    /// <param name="progress">How far the change is, from 0 to 1.</param>
    /// <returns>The pose.</returns>
    public static BarPose Left(Rect bar, double progress) => At(progress, bar, LeftStretch, LeftPulledUp, LeftJoined);

    /// <summary>Gets the right bar on its way.</summary>
    /// <param name="bar">The bar while music plays.</param>
    /// <param name="progress">How far the change is, from 0 to 1.</param>
    /// <returns>The pose.</returns>
    public static BarPose Right(Rect bar, double progress) => At(progress, bar, RightStretch, RightPulledUp, RightJoined);

    /// <summary>Gets how much of the triangle's colour shows. The bars keep theirs until they join.</summary>
    /// <param name="progress">How far the change is, from 0 to 1.</param>
    /// <returns>The share, from 0 to 1.</returns>
    public static double Fade(double progress) => Math.Clamp((progress - PulledUpAt) / (1 - PulledUpAt), 0, 1);

    private static BarPose At(double progress, Rect bar, BarPose stretch, BarPose pulledUp, BarPose joined)
    {
        var standing = new BarPose(bar.TopLeft, bar.TopRight, bar.BottomRight, bar.BottomLeft);
        var stretched = standing.Plus(stretch);

        // The bars stand on the ground, so their middle is half the full height above it.
        var middle = bar.Bottom / 2;
        return progress switch
        {
            < StretchedAt => standing.Toward(stretched, progress / StretchedAt),
            < PulledUpAt => stretched.Toward(Lower(pulledUp, middle), (progress - StretchedAt) / (PulledUpAt - StretchedAt)),
            _ => Lower(pulledUp, middle).Toward(Lower(joined, middle), Fade(progress)),
        };
    }

    private static BarPose Lower(BarPose pose, double distance)
    {
        var down = new Point(0, distance);
        return pose.Plus(new BarPose(down, down, down, down));
    }
}
