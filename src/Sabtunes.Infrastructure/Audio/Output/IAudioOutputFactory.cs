using System.Diagnostics.CodeAnalysis;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Opens devices. Slow: call off the UI thread, and only one at a time.
/// </summary>
internal interface IAudioOutputFactory
{
    /// <summary>Opens a device at the best sample rate for a track. Never opens another one instead.</summary>
    /// <param name="choice">The device.</param>
    /// <param name="sampleRate">The track's sample rate.</param>
    /// <param name="output">The open output.</param>
    /// <param name="problem">Why it did not open.</param>
    /// <returns><see langword="true"/> when it is open.</returns>
    bool TryOpen(
        OutputChoice choice,
        int sampleRate,
        [NotNullWhen(true)] out IAudioOutput? output,
        [NotNullWhen(false)] out OutputProblem? problem);

    /// <summary>Lets go of a driver that stayed loaded between two outputs.</summary>
    void ReleaseDriver();
}
