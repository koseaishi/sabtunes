using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.Controls;

/// <summary>
/// How a peak meter moves: it jumps up to a peak and falls back at a steady pace, so short peaks can be seen.
/// </summary>
internal static class PeakFall
{
    // A full bar empties in half a second: quick enough to follow a beat, slow enough not to flicker.
    private const double FallPerSecond = 2;

    /// <summary>Gets the level to show next.</summary>
    /// <param name="shown">The level shown now.</param>
    /// <param name="measured">The level just measured.</param>
    /// <param name="elapsed">The time since the last one was shown.</param>
    /// <returns>The level.</returns>
    public static StereoLevel Next(StereoLevel shown, StereoLevel measured, TimeSpan elapsed)
    {
        var fall = FallPerSecond * elapsed.TotalSeconds;
        return new StereoLevel(
            Math.Max(measured.Left, Math.Max(shown.Left - fall, 0)),
            Math.Max(measured.Right, Math.Max(shown.Right - fall, 0)));
    }
}
