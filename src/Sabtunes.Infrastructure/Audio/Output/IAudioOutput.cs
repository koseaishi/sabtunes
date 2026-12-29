using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// An open device with a mixer that feeds it. Thread-safe; closed by disposing.
/// </summary>
internal interface IAudioOutput : IDisposable
{
    /// <summary>Raised on any thread when the driver asks to be opened again.</summary>
    event Action? ReopenNeeded;

    /// <summary>Gets what this output was opened for.</summary>
    OutputChoice Choice { get; }

    /// <summary>Gets the name of the device that was opened.</summary>
    string DeviceName { get; }

    /// <summary>Gets the Windows id of the device that was opened, or empty when it has none.</summary>
    string EndpointId { get; }

    /// <summary>Gets the BASSmix mixer whose sound is heard.</summary>
    int Mixer { get; }

    int SampleRate { get; }

    /// <summary>Gets the bits per sample the device gets, or 0 when unknown.</summary>
    int BitsPerSample { get; }

    /// <summary>Tells whether tracks of a sample rate can play without opening the output again.</summary>
    /// <param name="sampleRate">The rate of a track.</param>
    /// <returns><see langword="true"/> when the output runs at the best rate for it.</returns>
    bool Suits(int sampleRate);

    /// <summary>Has nothing mixed in after what is buffered, until <see cref="Start"/>. Call it before changing tracks.</summary>
    void Hold();

    /// <summary>Drops what is still buffered and plays what the mixer gives from now on.</summary>
    /// <param name="volume">The volume, from 0 to 1.</param>
    /// <returns><see langword="false"/> on failure, which is logged.</returns>
    bool Start(double volume);

    /// <summary>Goes silent at once.</summary>
    void Stop();

    /// <summary>Fades out and then holds the mixer where it is.</summary>
    void Pause();

    /// <summary>Goes on after <see cref="Pause"/> and fades in.</summary>
    /// <param name="volume">The volume, from 0 to 1.</param>
    /// <returns><see langword="false"/> when the device does not go on, which is logged.</returns>
    bool Resume(double volume);

    /// <summary>Changes the volume.</summary>
    /// <param name="volume">The volume, from 0 to 1.</param>
    void SetVolume(double volume);

    /// <summary>Drops what is still buffered, after the mixer's sources were moved.</summary>
    /// <returns><see langword="false"/> when the device does not go on, which is logged.</returns>
    bool Flush();
}
