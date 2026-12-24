using System.Diagnostics.CodeAnalysis;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// Plays audio files gaplessly. Implemented on top of an audio library in Infrastructure.
/// </summary>
/// <remarks>
/// <see cref="TryOpen"/> may be called from any thread. All other members, and the events, belong to the
/// thread that created the engine (the UI thread). Every opened track handed to <see cref="Play"/> or
/// <see cref="TryQueueNext"/> becomes the engine's to release, whether or not the call succeeds.
/// </remarks>
public interface IAudioEngine
{
    /// <summary>Raised when the queued track became audible after the previous one ended.</summary>
    event EventHandler<AudioTrackEventArgs>? TrackAdvanced;

    /// <summary>Raised when the current track ended with nothing queued after it.</summary>
    event EventHandler? PlaybackEnded;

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

    /// <summary>Stops whatever is playing and starts this track.</summary>
    /// <param name="track">An opened track.</param>
    /// <param name="startAt">Where in the track to start; <see cref="TimeSpan.Zero"/> for the beginning.</param>
    /// <returns><see langword="false"/> when the track could not be started (the reason is logged).</returns>
    bool Play(IAudioTrack track, TimeSpan startAt);

    /// <summary>
    /// Sets the track to start the instant the current one ends, replacing a queued track that has not started.
    /// If the current track already ran out, the new one starts right away.
    /// </summary>
    /// <param name="track">An opened track.</param>
    /// <returns>
    /// <see langword="false"/> when nothing is playing, or the previously queued track has already started
    /// (wait for <see cref="TrackAdvanced"/>).
    /// </returns>
    bool TryQueueNext(IAudioTrack track);

    /// <summary>Removes the queued track, unless it has already started.</summary>
    /// <returns>
    /// <see langword="false"/> when the queued track has already started; <see cref="TrackAdvanced"/> will follow.
    /// </returns>
    bool ClearNext();

    /// <summary>Pauses with a short fade.</summary>
    void Pause();

    /// <summary>Resumes with a short fade.</summary>
    void Resume();

    /// <summary>Stops and releases the current and queued tracks.</summary>
    void Stop();

    /// <summary>Moves the current track to a position.</summary>
    /// <param name="position">The new position.</param>
    void Seek(TimeSpan position);
}
