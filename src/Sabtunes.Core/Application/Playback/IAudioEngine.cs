using System.Diagnostics.CodeAnalysis;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Plays audio files gaplessly. Implemented on top of an audio library in Infrastructure.
/// </summary>
/// <remarks>
/// <see cref="TryOpen"/> may be called from any thread. All other members, and the events, belong to the
/// thread that created the engine (the UI thread). Every opened track handed to <see cref="PlayAsync"/> or
/// <see cref="TryQueueNext"/> becomes the engine's to release, whether or not the call succeeds.
/// </remarks>
public interface IAudioEngine
{
    /// <summary>Raised when the queued track became audible after the previous one ended.</summary>
    event EventHandler<AudioTrackEventArgs>? TrackAdvanced;

    /// <summary>Raised when the current track ended with nothing queued after it.</summary>
    event EventHandler? PlaybackEnded;

    /// <summary>
    /// Raised when the device that is playing was removed or has to be opened again. The current track is still held,
    /// so its position can be read; <see cref="UseOutput"/> lets go of the device.
    /// </summary>
    event EventHandler<OutputInterruptedEventArgs>? OutputInterrupted;

    /// <summary>Gets the output that tracks play to.</summary>
    OutputChoice Output { get; }

    /// <summary>Gets why the last track did not start, or <see langword="null"/> when the device was not the reason.</summary>
    OutputProblem? OutputProblem { get; }

    /// <summary>Gets the formats of the current track and the output, or <see langword="null"/> when stopped.</summary>
    SignalPath? Signal { get; }

    /// <summary>Gets the playback state.</summary>
    PlayerState State { get; }

    /// <summary>Gets the audible position in the current track.</summary>
    TimeSpan Position { get; }

    /// <summary>Gets the length of the current track.</summary>
    TimeSpan Duration { get; }

    /// <summary>Gets or sets the output volume, from 0 (silent) to 1 (full).</summary>
    double Volume { get; set; }

    /// <summary>Measures how loud the music is right now, before the volume is applied.</summary>
    /// <returns>The peaks; silent unless playing.</returns>
    StereoLevel GetLevel();

    /// <summary>
    /// Opens a file for playback. Slow (it may scan the whole file for accurate seeking): call off the UI thread.
    /// </summary>
    /// <param name="path">The audio file.</param>
    /// <param name="gainDb">Gain to apply, in dB (ReplayGain); 0 for none.</param>
    /// <param name="track">The opened track; the caller owns it until it is passed to the engine.</param>
    /// <param name="error">Why the file could not be opened.</param>
    /// <returns><see langword="true"/> when the file was opened.</returns>
    bool TryOpen(string path, double gainDb, [NotNullWhen(true)] out IAudioTrack? track, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// Stops whatever is playing, releases the device and plays the following tracks to another one. It is opened
    /// by the next <see cref="PlayAsync"/>, also when the output is the same as before.
    /// </summary>
    /// <param name="output">Where to play.</param>
    void UseOutput(OutputChoice output);

    /// <summary>
    /// Stops whatever is playing and starts this track. Opens the device first if it is not open yet, or runs at
    /// another sample rate; that happens off the calling thread.
    /// </summary>
    /// <param name="track">An opened track.</param>
    /// <param name="startAt">Where in the track to start; <see cref="TimeSpan.Zero"/> for the beginning.</param>
    /// <returns>Whether it plays (the reason is logged if not).</returns>
    Task<PlayOutcome> PlayAsync(IAudioTrack track, TimeSpan startAt);

    /// <summary>
    /// Sets the track to start the instant the current one ends, replacing a queued track that has not started.
    /// If the current track already ran out, the new one starts right away.
    /// </summary>
    /// <param name="track">An opened track.</param>
    /// <returns>
    /// <see langword="false"/> when nothing is playing, the previously queued track has already started (wait for
    /// <see cref="TrackAdvanced"/>), or the device has to change its sample rate for this track, so that it can only
    /// start after the current one (<see cref="PlaybackEnded"/>).
    /// </returns>
    bool TryQueueNext(IAudioTrack track);

    /// <summary>Removes the queued track, unless it has already started.</summary>
    /// <returns>
    /// <see langword="false"/> when the queued track has already started; <see cref="TrackAdvanced"/> will follow.
    /// </returns>
    bool ClearNext();

    /// <summary>Changes the gain of the tracks the engine holds.</summary>
    /// <param name="currentDb">The gain of the current track, in dB.</param>
    /// <param name="nextDb">The gain of the queued track, in dB.</param>
    void ChangeGain(double currentDb, double nextDb);

    /// <summary>Pauses with a short fade.</summary>
    void Pause();

    /// <summary>Resumes with a short fade.</summary>
    void Resume();

    /// <summary>Stops and releases the current and queued tracks, and a device that other apps cannot use meanwhile.</summary>
    void Stop();

    /// <summary>Moves the current track to a position.</summary>
    /// <param name="position">The new position.</param>
    void Seek(TimeSpan position);
}
