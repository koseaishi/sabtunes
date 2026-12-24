namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// How loud the left and right channels are at one moment.
/// </summary>
/// <param name="Left">The left channel's peak, from 0 (silent) to 1 (full scale).</param>
/// <param name="Right">The right channel's peak, from 0 (silent) to 1 (full scale).</param>
public readonly record struct StereoLevel(double Left, double Right);
