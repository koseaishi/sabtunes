namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// An open device that fetches its samples from a BASS decoding channel by itself.
/// </summary>
internal interface IPullDevice : IDisposable
{
    /// <summary>Raised on any thread when the driver asks to be opened again.</summary>
    event Action? ReopenNeeded;

    string Name { get; }

    /// <summary>Gets the Windows id of the device, or empty when it has none.</summary>
    string EndpointId { get; }

    int SampleRate { get; }

    int BitsPerSample { get; }

    /// <summary>Gets how long a sample takes from the channel to the ear. Known once started.</summary>
    TimeSpan Latency { get; }

    /// <summary>Starts to fetch and play. Does nothing when it does already.</summary>
    /// <returns><see langword="false"/> on failure, which is logged.</returns>
    bool Start();

    /// <summary>Stops and drops what is buffered.</summary>
    void Stop();

    /// <summary>Drops what is buffered while playing, if that is quicker than playing it.</summary>
    /// <returns><see langword="false"/> when it does not play on, which is logged.</returns>
    bool Flush();
}
