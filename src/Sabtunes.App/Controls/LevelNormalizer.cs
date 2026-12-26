using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Controls;

/// <summary>
/// Makes a peak meter move as much in quiet music as in loud music: it shows how far the level is above or below
/// what it was over the last seconds, not how loud it is.
/// </summary>
internal sealed class LevelNormalizer
{
    // Quieter than this is silence, which must not be blown up into movement.
    private const double SilenceDecibels = -60;

    // How long it takes to get used to a louder or quieter part.
    private const double AdaptSeconds = 2;

    // A bigger jump than this, such as a drop after a soft intro, is a new part: get used to the rest of it at once.
    private const double MaxJumpDecibels = 12;

    // Where the usual level sits, and how far the usual ups and downs reach from there.
    private const double Middle = 0.45;
    private const double Swing = 0.35;

    // The least the usual ups and downs are taken for, so that a steady tone does not tremble.
    private const double MinSpreadDecibels = 0.35;
    private const double FirstSpreadDecibels = 3;

    private double? _usual;
    private double _spread = FirstSpreadDecibels;

    /// <summary>Gets what to show for a level, and gets used to it.</summary>
    /// <param name="measured">The level just measured.</param>
    /// <param name="elapsed">The time since the last one.</param>
    /// <returns>The level to show.</returns>
    public StereoLevel Next(StereoLevel measured, TimeSpan elapsed)
    {
        // Both channels are compared with the louder one, so that music on one side still shows on that side.
        var loudest = ToDecibels(Math.Max(measured.Left, measured.Right));
        if (loudest <= SilenceDecibels)
        {
            return default;
        }

        var usual = Math.Clamp(_usual ?? loudest, loudest - MaxJumpDecibels, loudest + MaxJumpDecibels);
        var share = 1 - Math.Exp(-elapsed.TotalSeconds / AdaptSeconds);
        _spread += (Math.Abs(loudest - usual) - _spread) * share;
        usual += (loudest - usual) * share;
        _usual = usual;
        return new StereoLevel(Place(measured.Left, usual), Place(measured.Right, usual));
    }

    private static double ToDecibels(double level) => level > 0 ? 20 * Math.Log10(level) : double.NegativeInfinity;

    private double Place(double level, double usual)
    {
        var decibels = ToDecibels(level);
        return decibels <= SilenceDecibels
            ? 0
            : Math.Clamp(Middle + (Swing * (decibels - usual) / Math.Max(_spread, MinSpreadDecibels)), 0, 1);
    }
}
