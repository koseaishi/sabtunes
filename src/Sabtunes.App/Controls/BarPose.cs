using System.Windows;

namespace Sabtunes.App.Controls;

/// <summary>
/// The four corners of a peak bar at one moment of its change into the paused triangle.
/// </summary>
/// <param name="TopLeft">The top left corner.</param>
/// <param name="TopRight">The top right corner.</param>
/// <param name="BottomRight">The bottom right corner.</param>
/// <param name="BottomLeft">The bottom left corner.</param>
internal readonly record struct BarPose(Point TopLeft, Point TopRight, Point BottomRight, Point BottomLeft)
{
    /// <summary>Gets the pose with each corner moved.</summary>
    /// <param name="offsets">How far, for each corner.</param>
    /// <returns>The moved pose.</returns>
    public BarPose Plus(BarPose offsets) => new(
        TopLeft + (Vector)offsets.TopLeft,
        TopRight + (Vector)offsets.TopRight,
        BottomRight + (Vector)offsets.BottomRight,
        BottomLeft + (Vector)offsets.BottomLeft);

    /// <summary>Gets the pose part of the way to another.</summary>
    /// <param name="next">The other pose.</param>
    /// <param name="share">How far, from 0 to 1.</param>
    /// <returns>The pose in between.</returns>
    public BarPose Toward(BarPose next, double share) => new(
        TopLeft + ((next.TopLeft - TopLeft) * share),
        TopRight + ((next.TopRight - TopRight) * share),
        BottomRight + ((next.BottomRight - BottomRight) * share),
        BottomLeft + ((next.BottomLeft - BottomLeft) * share));
}
