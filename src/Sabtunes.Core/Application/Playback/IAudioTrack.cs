namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// An audio file opened by <see cref="IAudioEngine.TryOpen"/>. Dispose it if it is never handed to the engine.
/// </summary>
public interface IAudioTrack : IDisposable
{
    /// <summary>Gets the track length.</summary>
    TimeSpan Duration { get; }
}
